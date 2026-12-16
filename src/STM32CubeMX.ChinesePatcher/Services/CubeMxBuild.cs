using System.Globalization;

namespace STM32CubeMX.ChinesePatcher.Services;

internal readonly record struct CubeMxBuild(Version Release, int? Candidate) : IComparable<CubeMxBuild>
{
    internal static bool TryParse(string? input, out CubeMxBuild build)
    {
        build = default;
        var parts = input?.Trim().TrimStart('>').Trim().Split('-', 2);
        if (parts is null || !Version.TryParse(parts[0], out var release)
            || release.Build < 0 || release.Revision >= 0 || release.ToString() != parts[0])
            return false;

        int? candidate = null;
        if (parts.Length == 2)
        {
            if (!parts[1].StartsWith("RC", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(parts[1].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number <= 0)
                return false;
            candidate = number;
        }
        build = new(release, candidate);
        return true;
    }

    public int CompareTo(CubeMxBuild other)
    {
        var releaseOrder = Release.CompareTo(other.Release);
        if (releaseOrder != 0) return releaseOrder;
        if (Candidate is not { } left) return other.Candidate is null ? 0 : 1;
        return other.Candidate is { } right ? left.CompareTo(right) : -1;
    }
}
