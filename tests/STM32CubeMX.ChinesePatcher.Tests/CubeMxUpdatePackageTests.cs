using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class CubeMxUpdatePackageTests
{
    private static readonly byte[] PackageBytes = "sample archive data"u8.ToArray();
    private static readonly CubeMxUpdatePackage Package = new("sample.zip", CubeMxUpdatePackage.Windows619.Source,
        PackageBytes.Length, Convert.ToHexString(SHA256.HashData(PackageBytes)));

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
