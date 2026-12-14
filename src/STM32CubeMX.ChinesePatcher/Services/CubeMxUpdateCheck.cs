using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed record CubeMxPairing(CubeMxInstallation Installation, PatchInspection Patch)
{
    public string Summary
    {
        get
        {
            var compatible = CubeMxCompatibility.GetApplyBlockReason(Installation) is null;
            var status = Patch.State switch
            {
                LocalizationState.Conflict or LocalizationState.Damaged => Patch.Message,
                _ when !compatible => Patch.HasManagedIniLine || Patch.State == LocalizationState.LegacyInstalled
                    ? "已配置汉化，但当前工具未验证此环境"
                    : "当前工具未验证此环境",
                LocalizationState.Installed => "已汉化，启动项、Agent 和词典匹配",
                LocalizationState.NeedsUpdate => Patch.Message,
                LocalizationState.LegacyInstalled => "旧版汉化可迁移",
                _ => "未启用汉化，当前工具支持此版本"
            };
            return $"{Installation.Version}  ·  JRE {Installation.JavaVersion}  ·  {status}";
        }
    }
}

internal sealed record CubeMxUpdateCheck(CubeMxPairing? Selected, CubeMxPairing? Automatic, CubeMxPairing? Previous = null)
{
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

    internal (string Message, bool CanDownload, bool RecommendUpdate) Assess(string targetBuild)
    {
        if (Selected is null)
        {
            return ("请先选择有效的 CubeMX 目录。", false, false);
        }

        var installation = Selected.Installation;
        var current = installation.Version.Trim().TrimStart('>').Trim();
        if (!Version.TryParse(current.Split('-')[0], out var installed) ||
            !Version.TryParse(targetBuild.Split('-')[0], out var target))
        {
            return ("版本无法确认，暂不建议更新。", false, false);
        }

        if (Selected.Patch.State is LocalizationState.Conflict or LocalizationState.Damaged)
        {
            return ("请先核对当前汉化配置，暂不建议更新本体。", false, false);
        }

        var supported = CubeMxCompatibility.GetApplyBlockReason(installation) is null;
        if (installed >= target)
        {
            var reason = installed > target ? "所选本体比更新包新。" : "所选本体已是同一发行版本，无需重复下载。";
            return (reason + (supported ? "" : "请先确认汉化工具支持此完整构建号和 JRE。"), false, false);
        }

        if (string.Equals(Automatic?.Installation.Version, targetBuild, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Previous?.Installation.Version, targetBuild, StringComparison.OrdinalIgnoreCase))
        {
            return ("另一目录已有目标版本，无需重复下载。请先核对两套目录。", false, false);
        }

        if (!CubeMxCompatibility.SupportsCubeMxVersion(targetBuild))
        {
            return ($"当前汉化包未验证 {targetBuild}，建议保留现有本体，先更新汉化工具。", true, false);
        }

        if (!supported || Selected.Patch.State is LocalizationState.LegacyInstalled or LocalizationState.NeedsUpdate)
        {
            return ("请先确认当前版本和汉化配置，暂不建议更新本体。", true, false);
        }

        return ($"可更新至 {targetBuild}。当前汉化包支持该构建，更新后需重新检查 JRE 和汉化状态。", true, true);
    }
}
