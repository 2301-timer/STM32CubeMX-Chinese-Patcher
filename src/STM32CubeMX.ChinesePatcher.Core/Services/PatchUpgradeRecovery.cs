using System.Globalization;
using STM32CubeMX.ChinesePatcher.Core.Models;

namespace STM32CubeMX.ChinesePatcher.Core.Services;

public static class PatchUpgradeRecovery
{
    public static UpgradeRecoveryAssessment Evaluate(
        CubeMxInstallation installation,
        PatchInspection inspection,
        LastAppliedPatchRecord? lastApplied)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(inspection);

        if (lastApplied is null
            || !IsSameInstallationPath(installation.RootPath, lastApplied.RootPath)
            || !IsPatchLost(inspection))
        {
            return UpgradeRecoveryAssessment.None;
        }

        var previousVersion = FileVersionSource.NormalizeVersion(lastApplied.Version);
        var currentVersion = FileVersionSource.NormalizeVersion(installation.Version);
        if (!IsUpgradedVersion(previousVersion, currentVersion))
        {
            return UpgradeRecoveryAssessment.None;
        }

        return new UpgradeRecoveryAssessment(
            true,
            previousVersion,
            currentVersion,
            $"检测到 STM32CubeMX 已从 {previousVersion} 升级到 {currentVersion}，原有汉化补丁已被清除，可点击“一键恢复”重新启用汉化。");
    }

    public static bool IsSameInstallationPath(string? leftPath, string? rightPath) =>
        TryNormalizeInstallationPath(leftPath, out var normalizedLeft)
        && TryNormalizeInstallationPath(rightPath, out var normalizedRight)
        && string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);

    public static bool TryNormalizeInstallationPath(string? path, out string normalizedPath)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            if (string.IsNullOrWhiteSpace(expanded))
            {
                return false;
            }

            normalizedPath = Path.GetFullPath(expanded)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return normalizedPath.Length > 0;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool IsPatchLost(PatchInspection inspection) =>
        !inspection.HasManagedIniLine
        && inspection.State is LocalizationState.NotInstalled or LocalizationState.NeedsUpdate;

    private static bool IsUpgradedVersion(string? previousVersion, string? currentVersion)
    {
        if (!TryParseBuild(previousVersion, out var previous, out var previousRc)
            || !TryParseBuild(currentVersion, out var current, out var currentRc))
        {
            return false;
        }

        return current > previous || (current == previous && currentRc > previousRc);
    }

    // CubeMX Windows builds use numeric versions with an optional -RC suffix.
    // A release follows its candidates. Unknown formats must not trigger a recovery prompt.
    private static bool TryParseBuild(string? value, out Version version, out long candidate)
    {
        version = new Version();
        candidate = long.MaxValue;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var parts = value.Split('-', 2);
        if (!Version.TryParse(parts[0], out var parsed))
        {
            return false;
        }

        version = new Version(parsed.Major, parsed.Minor, Math.Max(parsed.Build, 0), Math.Max(parsed.Revision, 0));
        if (parts.Length == 1)
        {
            return true;
        }

        if (!parts[1].StartsWith("RC", StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(parts[1].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var rc))
        {
            return false;
        }

        candidate = rc;
        return true;
    }
}
