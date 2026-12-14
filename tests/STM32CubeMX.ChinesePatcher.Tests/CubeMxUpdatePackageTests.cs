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
    [DataRow("6.19.0-RC3", "6.19.0-RC3", false, false)]
    [DataRow("6.19.0", "6.19.0-RC3", false, false)]
    [DataRow("6.20.0", "6.19.0-RC3", false, false)]
    [DataRow("未知", "6.19.0-RC3", false, false)]
    [DataRow("6.18.0-RC3", "6.19.0-RC3", true, true)]
    [DataRow("6.18.0-RC3", "6.19.0-RC2", true, false)]
    [DataRow("6.18.0-RC3", "6.18.1-RC2", true, true)]
    [DataRow("6.18.0-RC3", "6.18.1", true, false)]
    public void RecommendationRequiresNewerAndExactlySupportedBuild(string version, string target, bool download, bool recommend)
    {
        var check = new CubeMxUpdateCheck(new CubeMxPairing(
            new CubeMxInstallation("test", version, "21.0.10", DetectionSource.Manual),
            new PatchInspection(LocalizationState.Installed, "", true, true)), null);
        var result = check.Assess(target);
        Assert.AreEqual(download, result.CanDownload);
        Assert.AreEqual(recommend, result.RecommendUpdate);
    }

    [TestMethod]
    public void PreviousTargetBuildSuppressesDuplicateDownload()
    {
        var current = new CubeMxPairing(new CubeMxInstallation("current", "6.18.0-RC3", "21", DetectionSource.Manual),
            new PatchInspection(LocalizationState.NotInstalled, "", false, false));
        var previous = current with { Installation = current.Installation with { RootPath = "previous", Version = "6.19.0-RC3" } };
        var check = new CubeMxUpdateCheck(current, null, previous);
        var result = check.Assess(CubeMxUpdatePackage.Windows619.TargetBuild);
        Assert.IsFalse(result.CanDownload);
        Assert.IsFalse(result.RecommendUpdate);
    }

    [TestMethod]
    [DataRow(LocalizationState.Conflict)]
    [DataRow(LocalizationState.Damaged)]
    [DataRow(LocalizationState.LegacyInstalled)]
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
