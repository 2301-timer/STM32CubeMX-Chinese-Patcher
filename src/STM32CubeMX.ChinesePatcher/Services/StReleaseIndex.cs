using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Xml;
using System.Xml.Linq;

namespace STM32CubeMX.ChinesePatcher.Services;

internal static class StReleaseIndex
{
    private const string Source = "https://sw-center.st.com/packs/resource/utility/updaters.zip";
    private const int Limit = 4 * 1024 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = Limit };

    internal static async Task<Version> FetchAsync(CancellationToken token)
    {
        using var response = await Client.GetAsync(Source, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return Parse(stream);
    }

    internal static Version Parse(Stream stream)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry("STMUpdaterDefinitions.xml");
        if (entry is null || entry.Length > Limit) throw new InvalidDataException("ST 版本索引无效。");
        using var input = entry.Open();
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit
        });
        var root = XElement.Load(reader);
        var ns = root.Name.Namespace;
        if (root.Name != ns + "Packages") throw new InvalidDataException("ST 清单格式不符。");
        Version? latest = null;
        foreach (var pack in root.Elements(ns + "SoftUpdates").Elements(ns + "Software").Elements(ns + "PackDescription"))
        {
            var release = (string?)pack.Attribute("Release");
            if ((string?)pack.Attribute("Status") is not ("New" or "Active") ||
                release is null || !release.StartsWith("MX.", StringComparison.Ordinal) ||
                !Version.TryParse(release[3..], out var version) || version.Build < 0 || version.Revision >= 0 ||
                !pack.Elements(ns + "OS").Any(os => (string?)os.Attribute("Type") == "win")) continue;
            if (latest is null || version > latest) latest = version;
        }
        return latest ?? throw new InvalidDataException("未找到 Windows 版 CubeMX 发行记录。");
    }
}
