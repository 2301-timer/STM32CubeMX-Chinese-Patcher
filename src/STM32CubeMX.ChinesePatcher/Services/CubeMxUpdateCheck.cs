using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed record CubeMxPairing(CubeMxInstallation Installation, PatchInspection Patch)
{
    public string Summary
    {
        get
        {
            var level = CubeMxCompatibility.Evaluate(Installation).Level;
            var status = Patch.State switch
            {
                LocalizationState.Conflict or LocalizationState.Damaged => Patch.Message,
                _ when level == CompatibilityLevel.Blocked => "内置 JRE 不满足要求",
                _ when level == CompatibilityLevel.UnverifiedAllowed => Patch.HasManagedIniLine
                    ? "已配置汉化，当前构建未验证" : "当前构建未验证",
                LocalizationState.Installed => "已汉化，启动项、Agent 和词典匹配",
                LocalizationState.NeedsUpdate => Patch.Message,
                _ => "未启用汉化，当前工具支持此版本"
            };
            return $"{Installation.Version}  ·  JRE {Installation.JavaVersion}  ·  {status}";
        }
    }
}

internal sealed record CubeMxUpdateCheck(CubeMxPairing? Selected, CubeMxPairing? Automatic, CubeMxPairing? Previous = null)
{
    internal string? CurrentPath { get; init; }
    internal string? ProtectedPath { get; init; }
    internal string? CurrentFailure { get; init; }
    internal RunningState CurrentRunning { get; init; }
    internal bool ProtectionUsable { get; init; }
    internal string[] PoolPaths { get; init; } = [];

    internal static CubeMxUpdateCheck Inspect(InstallationDetector detector, PatchStateInspector inspector,
        string? selectedPath, string? previousPath = null)
    {
        CubeMxPairing? Read(CubeMxInstallation? installation) =>
            installation is null ? null : new(installation, inspector.Inspect(installation));

        var selected = detector.DetectManualPath(selectedPath).Installation;
        var automatic = detector.Detect().Installation;
        var previous = detector.DetectManualPath(previousPath).Installation;
        if (string.Equals(previous?.RootPath, selected?.RootPath, StringComparison.OrdinalIgnoreCase))
        {
            previous = null;
        }

        if (string.Equals(selected?.RootPath, automatic?.RootPath, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(previous?.RootPath, automatic?.RootPath, StringComparison.OrdinalIgnoreCase))
        {
            automatic = null;
        }

        return new(Read(selected), Read(automatic), Read(previous));
    }

    internal (string Message, bool RecommendUpdate) Assess(string targetBuild)
    {
        if (Selected is null)
        {
            return ("未检测到有效安装，可单独下载更新包。", false);
        }

        var installation = Selected.Installation;
        if (!CubeMxBuild.TryParse(installation.Version, out var installed) ||
            !CubeMxBuild.TryParse(targetBuild, out var target))
        {
            return ("版本无法确认，暂不建议更新。", false);
        }

        if (Selected.Patch.State is LocalizationState.Conflict or LocalizationState.Damaged)
        {
            return ("请先核对当前汉化配置，暂不建议更新本体。", false);
        }

        var supported = CubeMxCompatibility.Evaluate(installation).Level == CompatibilityLevel.Verified;
        var order = installed.CompareTo(target);
        if (order >= 0)
        {
            var reason = order > 0 ? "所选本体比更新包新。" : "所选本体已是同一构建，无需更新。";
            return (reason + (supported ? "" : "请先确认汉化工具支持此完整构建号和 JRE。"), false);
        }

        if (string.Equals(Automatic?.Installation.Version, targetBuild, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Previous?.Installation.Version, targetBuild, StringComparison.OrdinalIgnoreCase))
        {
            return ("另一目录已有目标版本，可直接切换。", false);
        }

        if (!CubeMxCompatibility.SupportsCubeMxVersion(targetBuild))
        {
            return ($"当前汉化包未验证 {targetBuild}，建议保留现有本体，先更新汉化工具。", false);
        }

        if (!supported || Selected.Patch.State == LocalizationState.NeedsUpdate)
        {
            return ("请先确认当前版本和汉化配置，暂不建议更新本体。", false);
        }

        return ($"可更新至 {targetBuild}。当前汉化包支持该构建，更新后需重新检查 JRE 和汉化状态。", true);
    }
}
