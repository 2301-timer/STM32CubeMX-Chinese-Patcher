using System.Diagnostics;
using System.IO;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed record InventoryItem(CubeMxInstallation Installation, string Reason, string? CleanupTarget)
{
    public bool CanSelect => CleanupTarget is not null;
    public string PathText => Installation.RootPath;
    public string Label => $"{Installation.Version}   ·   JRE {Installation.JavaVersion}   ·   {Reason}";
    public bool Selected { get; set; }
}

internal static class CubeMxInventory
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

    internal static IReadOnlyList<InventoryItem> Scan(InstallationDetector detector, ProcessStateService processes,
        CubeMxUpdateCheck check, string? saved, string? previous, string? extraParent)
    {
        var registered = new WindowsRegistrySource().ReadInstallations()
            .Select(i => Path.TrimEndingDirectorySeparator(i.RootPath)).ToHashSet(Paths);
        var candidates = new HashSet<string>(registered, Paths);
        candidates.UnionWith(check.PoolPaths);
        var parents = new HashSet<string>(Paths);
        foreach (var path in new[] { check.Selected?.Installation.RootPath, check.Automatic?.Installation.RootPath,
                     check.Previous?.Installation.RootPath, saved, previous })
        {
            if (path is null) continue;
            candidates.Add(path);
            if (Path.GetDirectoryName(path) is { } parent) parents.Add(parent);
        }
        if (extraParent is not null) parents.Add(extraParent);
        foreach (var parent in parents)
        {
            if (!Directory.Exists(parent)) continue;
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            candidates.UnionWith(Directory.EnumerateDirectories(parent, "*", options));
        }

        var found = new List<CubeMxInstallation>();
        foreach (var path in candidates)
        {
            try
            {
                if (detector.DetectManualPath(path).Installation is { } item && IsComplete(item)) found.Add(item);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                AppLog.Write("WARN", $"无法核对目录 {path}：{ex.Message}");
            }
        }

        var rows = found.DistinctBy(item => item.RootPath, Paths).OrderByDescending(Release)
            .Select(item => Classify(item, check, saved, previous, processes.GetState(item), registered.Contains(item.RootPath)))
            .ToList();
        foreach (var path in check.PoolPaths)
        {
            if (rows.Any(row => VersionQueue.Same(row.PathText, path))) continue;
            var unresolved = new CubeMxInstallation(path, "未知", "未知", DetectionSource.Manual);
            rows.Add(new InventoryItem(unresolved, "目录不可用或不完整 · 保留记录", null));
        }
        return rows;
    }

    private static Version? Release(CubeMxInstallation? item) =>
        Version.TryParse(item?.Version.Split('-')[0], out var version) ? version : null;

    internal static bool IsComplete(CubeMxInstallation item)
    {
        var java = Path.Combine(item.RootPath, "jre", "bin", "javaw.exe");
        var database = Path.Combine(item.RootPath, "db", "mcu", "families.xml");
        if (!File.Exists(java) || !File.Exists(database) || Release(item) is null ||
            !Version.TryParse(item.JavaVersion, out var release) ||
            FileVersionInfo.GetVersionInfo(item.ExecutablePath).ProductName != "STM32CubeMX") return false;
        var binary = FileVersionInfo.GetVersionInfo(java);
        return binary.ProductMajorPart == release.Major && binary.ProductMinorPart == release.Minor &&
               binary.ProductBuildPart == Math.Max(0, release.Build) && binary.ProductPrivatePart == Math.Max(0, release.Revision);
    }

    internal static InventoryItem Classify(CubeMxInstallation item, CubeMxUpdateCheck check,
        string? saved, string? previous, RunningState running, bool registered)
    {
        var root = item.RootPath;
        InventoryItem Keep(string reason) => new(item, reason, null);
        bool Same(string? path) => PatchUpgradeRecovery.IsSameInstallationPath(root, path);
        if (Same(check.Selected?.Installation.RootPath) || Same(saved)) return Keep("当前版本 · 保留");
        if (Same(check.Previous?.Installation.RootPath) || Same(previous)) return Keep("保护版本 · 保留");
        if (Same(check.Automatic?.Installation.RootPath)) return Keep("自动检测目录 · 保留");
        if (running != RunningState.Stopped) return Keep(running == RunningState.Running ? "运行中" : "进程状态未知");
        if (check.ProtectedPath is not null && !check.ProtectionUsable) return Keep("保护版本未通过复检 · 暂保留");
        if (Release(check.Selected?.Installation) is not { } current || Release(check.Previous?.Installation) is not { } prior ||
            Release(item) is not { } version || version >= current || version >= prior) return Keep("保留，未确认早于两套版本");

        var uninstall = Path.Combine(root, "Uninstaller", "uninstall.bat");
        if (registered)
        {
            return File.Exists(uninstall) && File.Exists(Path.Combine(root, "Uninstaller", "uninstaller.jar"))
                ? new(item, "旧版 · 定位卸载程序", uninstall) : Keep("未找到卸载程序");
        }
        return new(item, "旧版 · 定位目录核对", root);
    }
}
