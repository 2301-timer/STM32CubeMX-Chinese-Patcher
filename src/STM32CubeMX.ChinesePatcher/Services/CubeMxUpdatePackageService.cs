using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed record CubeMxUpdatePackage(string FileName, Uri Source, long Size, string Sha256, string TargetBuild)
{
    // Pinned Windows archive checked against the ST update manifest.
    internal static CubeMxUpdatePackage Windows619 { get; } = new(
        "stm32cube_mx_v6190-win.zip",
        new Uri("https://sw-center.st.com/packs/resource/library/stm32cube_mx_v6190-win.zip"),
        680_306_604,
        "CAF13D7B96DA2D0DD3EB73C901C1CADC5DBDDA728132F5185D9582496B4F59C1",
        "6.19.0-RC3");
}

internal sealed class CubeMxUpdatePackageService(HttpClient client, CubeMxUpdatePackage package, string cacheDirectory)
{
    private const int BufferSize = 128 * 1024;
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(45);
    private static readonly HttpClient OfficialClient = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectTimeout = TimeSpan.FromSeconds(15)
    }) { Timeout = TimeSpan.FromSeconds(45) };

    internal static CubeMxUpdatePackageService CreateDefault() => new(
        OfficialClient, CubeMxUpdatePackage.Windows619,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "STM32CubeMX-Chinese-Patcher", "cubemx-packages"));

    internal async Task VerifyLocalAsync(string path, CancellationToken cancellationToken)
    {
        if (!await MatchesAsync(path, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidDataException("文件大小或 SHA-256 不匹配。请选择完整的 ST 6.19.0 Windows 更新包。");
        }
    }

    private string ReferencePath => Path.Combine(cacheDirectory, package.FileName + ".path");

    internal async Task RememberLocalAsync(string path, CancellationToken cancellationToken)
    {
        await VerifyLocalAsync(path, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(cacheDirectory);
        AssertNotLink(cacheDirectory);
        AssertNotLink(ReferencePath);
        if (!new InstallationPreference(ReferencePath).Save(Path.GetFullPath(path)))
        {
            throw new IOException("ZIP 校验通过，但无法保存路径。请检查缓存目录权限。");
        }
    }

    internal async Task<string?> FindVerifiedAsync(CancellationToken cancellationToken)
    {
        var cached = Path.Combine(cacheDirectory, package.FileName);
        var remembered = new InstallationPreference(ReferencePath).Read();
        foreach (var path in new[] { cached, remembered }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (path is null || !File.Exists(path))
            {
                continue;
            }

            try
            {
                if (await MatchesAsync(path, cancellationToken).ConfigureAwait(false))
                {
                    return path;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Write("WARN", $"无法校验现有 ZIP：{ex.Message}");
            }
        }

        return null;
    }

    internal async Task<string> DownloadAsync(IProgress<long> progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(cacheDirectory);
        AssertNotLink(cacheDirectory);
        var finalPath = Path.Combine(cacheDirectory, package.FileName);
        var partialPath = finalPath + ".part";
        var lockPath = finalPath + ".lock";
        AssertNotLink(lockPath);
        using var cacheLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        AssertNotLink(finalPath);
        AssertNotLink(partialPath);
        var verified = await FindVerifiedAsync(cancellationToken).ConfigureAwait(false);
        if (verified is not null)
        {
            progress.Report(package.Size);
            return verified;
        }

        await using (var partial = new FileStream(partialPath, FileMode.OpenOrCreate, FileAccess.Write,
                         FileShare.None, BufferSize, FileOptions.Asynchronous))
        {
            if (partial.Length > package.Size)
            {
                partial.SetLength(0);
            }

            if (partial.Length < package.Size)
            {
                await TransferAsync(partial, progress, cancellationToken).ConfigureAwait(false);
            }
        }

        progress.Report(package.Size);
        if (!await MatchesAsync(partialPath, cancellationToken).ConfigureAwait(false))
        {
            using var invalid = new FileStream(partialPath, FileMode.Truncate, FileAccess.Write, FileShare.None);
            throw new InvalidDataException("下载文件 SHA-256 不匹配，已清空失败的缓存。请重新下载或选择本地 ZIP。");
        }

        cancellationToken.ThrowIfCancellationRequested();
        File.Move(partialPath, finalPath, overwrite: true);
        return finalPath;
    }

    internal async Task TestDownloadAsync(IProgress<long> progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(cacheDirectory);
        AssertNotLink(cacheDirectory);
        var path = Path.Combine(cacheDirectory, Path.GetRandomFileName());
        await using var temp = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            BufferSize, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await TransferAsync(temp, progress, cancellationToken).ConfigureAwait(false);
        temp.Position = 0;
        var hash = await SHA256.HashDataAsync(temp, cancellationToken).ConfigureAwait(false);
        if (Convert.ToHexString(hash) != package.Sha256)
        {
            throw new InvalidDataException("测试下载的 SHA-256 不匹配。");
        }
    }

    private async Task TransferAsync(FileStream partial, IProgress<long> progress, CancellationToken cancellationToken)
    {
        var offset = partial.Length;
        using var request = new HttpRequestMessage(HttpMethod.Get, package.Source);
        if (offset > 0)
        {
            request.Headers.Range = new RangeHeaderValue(offset, null);
        }

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var headers = response.Content.Headers;
        if (response.StatusCode == HttpStatusCode.OK && headers.ContentRange is null)
        {
            offset = 0; // The server ignored Range and is sending a full replacement.
        }
        else if (response.StatusCode != HttpStatusCode.PartialContent || offset == 0 ||
                 headers.ContentRange is not { Unit: "bytes" } range ||
                 range.From != offset || range.To != package.Size - 1 || range.Length != package.Size)
        {
            throw new InvalidDataException("ST 返回的下载范围不正确，未写入续传数据。");
        }

        if (headers.ContentEncoding.Count != 0 ||
            (headers.ContentLength is long length && length != package.Size - offset))
        {
            throw new InvalidDataException("ST 返回的下载长度或编码不符合预期，未写入续传数据。");
        }

        partial.SetLength(offset);
        partial.Position = offset;
        progress.Report(offset);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        idle.CancelAfter(ReadTimeout);
        await using var body = await response.Content.ReadAsStreamAsync(idle.Token).ConfigureAwait(false);
        var buffer = new byte[BufferSize];
        var reportTimer = Stopwatch.StartNew();
        while (offset < package.Size)
        {
            idle.CancelAfter(ReadTimeout);
            var count = await body.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
            if (count == 0 || count > package.Size - offset)
            {
                throw new IOException("下载未收到预期长度的数据。可重试续传或选择本地 ZIP。");
            }

            await partial.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            offset += count;
            if (offset == package.Size || reportTimer.ElapsedMilliseconds >= 100)
            {
                progress.Report(offset);
                reportTimer.Restart();
            }
        }
    }

    private async Task<bool> MatchesAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return stream.Length == package.Size &&
               Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false)) == package.Sha256;
    }

    private static void AssertNotLink(string path)
    {
        if (new FileInfo(path).LinkTarget is not null ||
            ((File.Exists(path) || Directory.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)))
        {
            throw new IOException("更新包缓存包含链接，已停止写入。");
        }
    }
}
