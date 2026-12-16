using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class CubeMxUpdatePackageTests
{
    private static readonly byte[] PackageBytes = "sample archive data"u8.ToArray();
    private static readonly CubeMxUpdatePackage Package = new("sample.zip", CubeMxUpdatePackage.Windows619.Source,
        PackageBytes.Length, Convert.ToHexString(SHA256.HashData(PackageBytes)), "6.19.0-RC3");

    [TestMethod]
    public async Task LocalZipIsRecheckedAndReusedAcrossSessionsWithoutCopying()
    {
        using var folder = new TempFolder();
        using var client = CreateClient(_ => throw new AssertFailedException("Unexpected download"));
        var cache = Path.Combine(folder.Path, "cache");
        var local = Path.Combine(folder.Path, "existing.zip");
        File.WriteAllBytes(local, PackageBytes);
        await new CubeMxUpdatePackageService(client, Package, cache).RememberLocalAsync(local, CancellationToken.None);
        var reopened = new CubeMxUpdatePackageService(client, Package, cache);
        Assert.AreEqual(local, await reopened.FindVerifiedAsync(CancellationToken.None));
        Assert.AreEqual(local, await reopened.DownloadAsync(new Progress<long>(), CancellationToken.None));
        Assert.IsFalse(File.Exists(Path.Combine(cache, Package.FileName)));
        File.WriteAllBytes(local, new byte[PackageBytes.Length]);
        Assert.IsNull(await reopened.FindVerifiedAsync(CancellationToken.None));
        File.Delete(local);
        Assert.IsNull(await reopened.FindVerifiedAsync(CancellationToken.None));
    }

    [TestMethod]
    [DataRow("6.19.0-RC3", "6.19.0-RC3", false)]
    [DataRow("6.19.0-RC10", "6.19.0-RC3", false)]
    [DataRow("6.18.0-RC3", "6.18.0", true)]
    [DataRow("6.19.0", "6.19.0-RC3", false)]
    [DataRow("6.20.0", "6.19.0-RC3", false)]
    [DataRow("未知", "6.19.0-RC3", false)]
    [DataRow("6.18.0-RC3", "6.19.0-RC3", true)]
    [DataRow("6.18.0-RC9", "6.19.0-RC3", false)]
    [DataRow("6.18.0-RC3", "6.19.0-RC2", false)]
    [DataRow("6.18.0-RC3", "6.18.1-RC2", true)]
    [DataRow("6.18.0-RC3", "6.18.1", false)]
    public void RecommendationRequiresNewerAndExactlySupportedBuild(string version, string target, bool recommend)
    {
        var check = new CubeMxUpdateCheck(new CubeMxPairing(
            new CubeMxInstallation("test", version, "21.0.10", DetectionSource.Manual),
            new PatchInspection(LocalizationState.Installed, "", true, true)), null);
        var result = check.Assess(target);
        Assert.AreEqual(recommend, result.RecommendUpdate);
    }

    [TestMethod]
    public void PreviousTargetBuildSuppressesUpdateRecommendation()
    {
        var current = new CubeMxPairing(new CubeMxInstallation("current", "6.18.0-RC3", "21", DetectionSource.Manual),
            new PatchInspection(LocalizationState.NotInstalled, "", false, false));
        var previous = current with { Installation = current.Installation with { RootPath = "previous", Version = "6.19.0-RC3" } };
        var check = new CubeMxUpdateCheck(current, null, previous);
        var result = check.Assess(CubeMxUpdatePackage.Windows619.TargetBuild);
        Assert.IsFalse(result.RecommendUpdate);
    }

    [TestMethod]
    public void NoInstallationAllowsStandaloneDownloadWithoutRecommendingUpgrade()
    {
        var advice = new CubeMxUpdateCheck(null, null).Assess(Package.TargetBuild);
        Assert.IsFalse(advice.RecommendUpdate);
        StringAssert.Contains(advice.Message, "单独下载");
    }

    [TestMethod]
    public async Task MissingRememberedZipCanBeDownloadedAndRetained()
    {
        using var folder = new TempFolder();
        var local = Path.Combine(folder.Path, "moved.zip");
        File.WriteAllBytes(local, PackageBytes);
        using var client = CreateClient(_ => Respond(HttpStatusCode.OK, PackageBytes));
        var service = new CubeMxUpdatePackageService(client, Package, folder.Path);
        await service.RememberLocalAsync(local, CancellationToken.None);
        File.Delete(local);
        Assert.IsNull(await service.FindVerifiedAsync(CancellationToken.None));
        var saved = await service.DownloadAsync(new Progress<long>(), CancellationToken.None);
        Assert.AreEqual(Path.Combine(folder.Path, Package.FileName), saved);
        CollectionAssert.AreEqual(PackageBytes, File.ReadAllBytes(saved));
        Assert.AreEqual(saved, await new CubeMxUpdatePackageService(client, Package, folder.Path).FindVerifiedAsync(CancellationToken.None));
    }

    [TestMethod]
    [DataRow(LocalizationState.Conflict)]
    [DataRow(LocalizationState.Damaged)]
    [DataRow(LocalizationState.NeedsUpdate)]
    public void UnresolvedPatchSuppressesUpdateRecommendation(LocalizationState state)
    {
        var selected = new CubeMxPairing(new CubeMxInstallation("test", "6.18.0-RC3", "21", DetectionSource.Manual),
            new PatchInspection(state, "", false, false));
        Assert.IsFalse(new CubeMxUpdateCheck(selected, null).Assess("6.18.1-RC2").RecommendUpdate);
    }

    [TestMethod]
    public async Task InterruptedDownloadResumesAndReusesVerifiedFile()
    {
        using var folder = new TempFolder();
        const int prefixLength = 5;
        var calls = 0;
        using var client = CreateClient(request => ++calls switch
        {
            1 => Respond(HttpStatusCode.OK, PackageBytes[..prefixLength], PackageBytes.Length),
            2 => Resume(request, prefixLength),
            _ => throw new AssertFailedException("Verified file should not be downloaded again.")
        });
        var service = new CubeMxUpdatePackageService(client, Package, folder.Path);
        var final = Path.Combine(folder.Path, Package.FileName);
        var progress = new Progress<long>();
        try
        {
            await service.DownloadAsync(progress, CancellationToken.None);
            Assert.Fail("An incomplete body must not become a verified cache file.");
        }
        catch (IOException)
        {
            Assert.IsFalse(File.Exists(final));
            CollectionAssert.AreEqual(PackageBytes[..prefixLength], File.ReadAllBytes(final + ".part"));
        }

        Assert.AreEqual(final, await service.DownloadAsync(progress, CancellationToken.None));
        Assert.AreEqual(final, await service.DownloadAsync(progress, CancellationToken.None));
        CollectionAssert.AreEqual(PackageBytes, File.ReadAllBytes(final));
        Assert.IsFalse(File.Exists(final + ".part"));
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task MismatchedRangeLeavesPartialUntouched()
    {
        using var folder = new TempFolder();
        var partial = Path.Combine(folder.Path, Package.FileName + ".part");
        File.WriteAllBytes(partial, PackageBytes[..5]);
        using var client = CreateClient(request =>
        {
            Assert.AreEqual("bytes=5-", request.Headers.Range?.ToString());
            return Partial(3);
        });
        var service = new CubeMxUpdatePackageService(client, Package, folder.Path);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => service.DownloadAsync(new Progress<long>(), CancellationToken.None));
        CollectionAssert.AreEqual(PackageBytes[..5], File.ReadAllBytes(partial));
    }

    [TestMethod]
    public async Task FullResponseReplacesPartialWhenServerIgnoresRange()
    {
        using var folder = new TempFolder();
        File.WriteAllBytes(Path.Combine(folder.Path, Package.FileName + ".part"), PackageBytes[..5]);
        using var client = CreateClient(request =>
        {
            Assert.AreEqual("bytes=5-", request.Headers.Range?.ToString());
            return Respond(HttpStatusCode.OK, PackageBytes);
        });
        var service = new CubeMxUpdatePackageService(client, Package, folder.Path);
        var result = await service.DownloadAsync(new Progress<long>(), CancellationToken.None);
        CollectionAssert.AreEqual(PackageBytes, File.ReadAllBytes(result));
    }

    [TestMethod]
    public async Task CorruptPayloadCannotBecomeVerifiedCacheOrPassLocalCheck()
    {
        using var folder = new TempFolder();
        var corrupt = PackageBytes.ToArray();
        corrupt[0] ^= 1;
        var local = Path.Combine(folder.Path, "local.zip");
        File.WriteAllBytes(local, corrupt);
        using var client = CreateClient(_ => Respond(HttpStatusCode.OK, corrupt));
        var service = new CubeMxUpdatePackageService(client, Package, folder.Path);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => service.VerifyLocalAsync(local, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => service.DownloadAsync(new Progress<long>(), CancellationToken.None));
        Assert.IsFalse(File.Exists(Path.Combine(folder.Path, Package.FileName)));
        File.WriteAllBytes(local, PackageBytes);
        await service.VerifyLocalAsync(local, CancellationToken.None);
        CollectionAssert.AreEqual(PackageBytes, File.ReadAllBytes(local));
    }

    private static HttpResponseMessage Resume(HttpRequestMessage request, int start)
    {
        Assert.AreEqual($"bytes={start}-", request.Headers.Range?.ToString());
        return Partial(start);
    }

    [TestMethod]
    [DataRow("success")]
    [DataRow("corrupt")]
    [DataRow("cancel")]
    public async Task TestTransferDoesNotReuseOrReplaceCache(string outcome)
    {
        using var folder = new TempFolder();
        using var cancellation = new CancellationTokenSource();
        var archive = Path.Combine(folder.Path, Package.FileName);
        File.WriteAllBytes(archive, PackageBytes);
        File.WriteAllBytes(archive + ".part", PackageBytes[..3]);
        var calls = 0;
        using var client = CreateClient(request =>
        {
            calls++;
            Assert.IsNull(request.Headers.Range);
            if (outcome == "cancel") cancellation.Cancel();
            return Respond(HttpStatusCode.OK, outcome == "corrupt" ? new byte[PackageBytes.Length] : PackageBytes);
        });
        var service = new CubeMxUpdatePackageService(client, Package, folder.Path);
        Task Transfer() => service.TestDownloadAsync(new Progress<long>(), cancellation.Token);
        if (outcome == "success") await Transfer();
        else if (outcome == "cancel") await Assert.ThrowsAsync<OperationCanceledException>(Transfer);
        else await Assert.ThrowsExactlyAsync<InvalidDataException>(Transfer);
        Assert.AreEqual(1, calls);
        Assert.HasCount(2, Directory.GetFiles(folder.Path));
        CollectionAssert.AreEqual(PackageBytes, File.ReadAllBytes(archive));
        CollectionAssert.AreEqual(PackageBytes[..3], File.ReadAllBytes(archive + ".part"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void InventoryKeepsBothVersionsInEitherDirection(bool reverse)
    {
        static CubeMxPairing Pair(string root, string version) => new(
            new CubeMxInstallation(root, version, "21.0.10", DetectionSource.Manual),
            new PatchInspection(LocalizationState.Installed, "", true, true));
        var recent = Pair("recent", "6.19.0-RC3");
        var backup = Pair("backup", "6.18.0-RC3");
        var old = Pair("old", "6.10.0-RC9");
        var check = new CubeMxUpdateCheck(reverse ? backup : recent, null, reverse ? recent : backup);
        InventoryItem Row(CubeMxPairing pair, RunningState running = RunningState.Stopped) =>
            CubeMxInventory.Classify(pair.Installation, check, null, null, running, false);
        Assert.IsFalse(Row(recent).CanSelect);
        Assert.IsFalse(Row(backup).CanSelect);
        Assert.IsFalse(Row(Pair("other", "6.18.0")).CanSelect);
        Assert.IsFalse(Row(old, RunningState.Running).CanSelect);
        Assert.IsFalse(Row(old, RunningState.Unknown).CanSelect);
        Assert.IsTrue(Row(old).CanSelect);
        Assert.IsFalse(Row(old).Selected);
        Assert.IsFalse(CubeMxInventory.Classify(old.Installation, check with { Previous = null }, null, null,
            RunningState.Stopped, false).CanSelect);
        Assert.IsFalse(CubeMxInventory.Classify(old.Installation, check, null, "OLD", RunningState.Stopped, false).CanSelect);
        Assert.IsFalse(CubeMxInventory.Classify(old.Installation, check, @".\OLD\", null, RunningState.Stopped, false).CanSelect);
    }

    private static HttpResponseMessage Partial(int start)
    {
        var response = Respond(HttpStatusCode.PartialContent, PackageBytes[start..]);
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, PackageBytes.Length - 1, PackageBytes.Length);
        return response;
    }

    private static HttpResponseMessage Respond(HttpStatusCode status, byte[] bytes, long? length = null)
    {
        var response = new HttpResponseMessage(status) { Content = new ByteArrayContent(bytes) };
        response.Content.Headers.ContentLength = length ?? bytes.Length;
        return response;
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond) => new(new Handler(respond));

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class TempFolder : IDisposable
    {
        internal string Path { get; } = Directory.CreateTempSubdirectory("cubemx-package-test-").FullName;
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
