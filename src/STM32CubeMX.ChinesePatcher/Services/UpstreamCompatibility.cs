using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed record UpstreamCompatibility(string Tag, IReadOnlySet<string> Builds)
{
    private static readonly UpdateOptions Options = new();
    private static readonly string Repository = $"{Options.RepositoryOwner}/{Options.RepositoryName}";
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false
    }) { Timeout = Options.CheckTimeout, MaxResponseContentBufferSize = 512 * 1024 };

    internal static async Task<UpstreamCompatibility> FetchAsync(CancellationToken token)
    {
        // Resolve the published release, never the development branch or a prerelease.
        using var latest = await Client.GetAsync($"https://github.com/{Repository}/releases/latest", token)
            .ConfigureAwait(false);
        if (latest.StatusCode is not (HttpStatusCode.Found or HttpStatusCode.MovedPermanently))
            throw new InvalidDataException("无法确认上游最新正式版。");
        var tag = ParseTag(latest.Headers.Location);
        var text = await Client.GetStringAsync($"https://raw.githubusercontent.com/{Repository}/{tag}/README.md", token)
            .ConfigureAwait(false);
        return Parse(tag, text);
    }

    internal static string ParseTag(Uri? location)
    {
        var prefix = $"https://github.com/{Repository}/releases/tag/";
        if (location is not { IsAbsoluteUri: true } || !location.AbsoluteUri.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException("上游发布地址不匹配。");
        var tag = location.AbsoluteUri[prefix.Length..];
        if (!Regex.IsMatch(tag, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new InvalidDataException("无法确认上游正式版本号。");
        return tag;
    }

    internal static UpstreamCompatibility Parse(string tag, string text)
    {
        HashSet<string>? builds = null;
        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } line)
        {
            var cells = line.Trim().Split('|', StringSplitOptions.TrimEntries);
            if (cells.Length != 4 || cells[0] != "" || cells[1] != "已验证的 STM32CubeMX" || cells[3] != "") continue;
            if (builds is not null) throw new InvalidDataException("上游有多份兼容表。");
            builds = new(StringComparer.OrdinalIgnoreCase);
            foreach (var value in cells[2].Split('、', StringSplitOptions.TrimEntries))
            {
                if (!Regex.IsMatch(value, @"\A`[0-9]+\.[0-9]+\.[0-9]+(?:-RC[0-9]+)?`\z"))
                    throw new InvalidDataException("无法解析已验证构建号。");
                builds.Add(value[1..^1]);
            }
        }
        return new(tag, builds ?? throw new InvalidDataException("未找到上游已验证版本表。"));
    }

    internal static string TargetBuildFor(Version release)
    {
        // The ST index exposes an edition number, not the executable build inside the ZIP.
        var pinned = CubeMxUpdatePackage.Windows619.TargetBuild;
        return CubeMxBuild.TryParse(pinned, out var known) && release == known.Release
            ? pinned : release.ToString();
    }
}
