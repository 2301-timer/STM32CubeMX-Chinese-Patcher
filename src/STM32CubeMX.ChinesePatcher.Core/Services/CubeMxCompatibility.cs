using STM32CubeMX.ChinesePatcher.Core.Models;

namespace STM32CubeMX.ChinesePatcher.Core.Services;

public static class CubeMxCompatibility
{
    public const string LatestValidatedVersion = "6.19.0-RC3";
    public const string SupportedVersionRange = "6.16.0-RC4、6.17.0、6.18.0、6.18.0-RC3、6.18.1-RC2、" + LatestValidatedVersion;
    public const string UnverifiedAllowedMessage =
        "当前版本尚未经过完整人工回归，已启用安全降级保护，如遇异常可随时一键回退。";
    public const string VersionCompatibilitySummary =
        "已验证完整版本：" + SupportedVersionRange
        + "（需内置 JRE 21+）；未验证新版在满足 JRE 21+ 且无外部 -javaagent 冲突时可在安全降级保护下启用，并始终支持一键回退。";

    private static readonly HashSet<string> ValidatedCubeMxVersions = new(StringComparer.OrdinalIgnoreCase)
    {
        "6.16.0-RC4",
        "6.17.0",
        "6.18.0",
        "6.18.0-RC3",
        "6.18.1-RC2",
        LatestValidatedVersion,
    };

    public static bool SupportsCubeMxVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        var normalizedVersion = version.Trim().TrimStart('>').Trim();
        return ValidatedCubeMxVersions.Contains(normalizedVersion);
    }

    public static bool SupportsJavaVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        var value = version.AsSpan().TrimStart();
        var digitCount = 0;
        while (digitCount < value.Length && char.IsAsciiDigit(value[digitCount]))
        {
            digitCount++;
        }

        return digitCount > 0
            && int.TryParse(value[..digitCount], out var major)
            && major >= 21;
    }

    public static CompatibilityAssessment Evaluate(CubeMxInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);

        var isVerifiedVersion = SupportsCubeMxVersion(installation.Version);
        var isJavaSupported = SupportsJavaVersion(installation.JavaVersion);
        if (!isJavaSupported)
        {
            return new CompatibilityAssessment(
                CompatibilityLevel.Blocked,
                $"当前汉化载荷要求内置 JRE 21 或更高版本，检测到：{installation.JavaVersion}。已禁用汉化，已有汉化仍可回退。",
                isVerifiedVersion,
                false);
        }

        if (isVerifiedVersion)
        {
            return new CompatibilityAssessment(
                CompatibilityLevel.Verified,
                $"当前 STM32CubeMX {installation.Version}（JRE {installation.JavaVersion}）已通过兼容验证。",
                true,
                true);
        }

        return new CompatibilityAssessment(
            CompatibilityLevel.UnverifiedAllowed,
            UnverifiedAllowedMessage,
            false,
            true);
    }

    public static CompatibilityAssessment Evaluate(
        CubeMxInstallation installation,
        RunningState runningState,
        PatchInspection inspection)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(inspection);

        var baseAssessment = Evaluate(installation);
        if (runningState == RunningState.Running)
        {
            return baseAssessment with
            {
                Level = CompatibilityLevel.Blocked,
                Message = "STM32CubeMX 正在运行，请关闭后再操作。"
            };
        }

        if (runningState == RunningState.Unknown)
        {
            return baseAssessment with
            {
                Level = CompatibilityLevel.Blocked,
                Message = "无法确认 STM32CubeMX 的运行状态，请确认软件已关闭后重新检测。"
            };
        }

        if (!baseAssessment.IsJavaSupported)
        {
            return baseAssessment;
        }

        if (inspection.State == LocalizationState.Conflict)
        {
            return baseAssessment with
            {
                Level = CompatibilityLevel.Blocked,
                Message = inspection.Message
            };
        }

        return baseAssessment;
    }

    public static string? GetApplyBlockReason(CubeMxInstallation installation)
    {
        var assessment = Evaluate(installation);
        return assessment.Level == CompatibilityLevel.Blocked ? assessment.Message : null;
    }

    public static string? GetApplyBlockReason(
        CubeMxInstallation installation,
        RunningState runningState,
        PatchInspection inspection)
    {
        var assessment = Evaluate(installation, runningState, inspection);
        return assessment.Level == CompatibilityLevel.Blocked ? assessment.Message : null;
    }

    public static string FormatStatusMessage(
        CompatibilityAssessment assessment,
        PatchInspection inspection)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(inspection);

        if (assessment.Level == CompatibilityLevel.Blocked)
        {
            return assessment.Message;
        }

        if (assessment.Level == CompatibilityLevel.UnverifiedAllowed)
        {
            return inspection.State switch
            {
                LocalizationState.Installed => $"当前版本已汉化。{UnverifiedAllowedMessage}",
                LocalizationState.NeedsUpdate => $"当前汉化需要更新。{UnverifiedAllowedMessage}",
                LocalizationState.Damaged => $"{inspection.Message}{UnverifiedAllowedMessage}",
                _ => UnverifiedAllowedMessage
            };
        }

        return inspection.State switch
        {
            LocalizationState.NotInstalled => inspection.PayloadMatches
                ? "当前版本已验证兼容，汉化已回退（载荷保留），可随时重新启用。"
                : "当前版本已验证兼容，可直接一键汉化。",
            _ => inspection.Message
        };
    }

    public static string FormatStatusMessage(
        CompatibilityAssessment assessment,
        PatchInspection inspection,
        UpgradeRecoveryAssessment? upgradeRecovery)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(inspection);

        if (upgradeRecovery is not { IsRecoveryAvailable: true })
        {
            return FormatStatusMessage(assessment, inspection);
        }

        if (assessment.Level == CompatibilityLevel.Blocked)
        {
            return $"检测到 STM32CubeMX 已从 {upgradeRecovery.PreviousVersion} 升级到 {upgradeRecovery.CurrentVersion} 且原有汉化补丁已丢失；{assessment.Message}";
        }

        if (assessment.Level == CompatibilityLevel.UnverifiedAllowed)
        {
            return $"{upgradeRecovery.Message}{UnverifiedAllowedMessage}";
        }

        return upgradeRecovery.Message;
    }
}
