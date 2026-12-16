using System.IO;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed record VersionQueue(string Current, string? Protected, string[] Pool)
{
    internal static bool Same(string? left, string? right) => PatchUpgradeRecovery.IsSameInstallationPath(left, right);

    internal static VersionQueue Change(string current, string? protection, params IEnumerable<string?> candidates) =>
        new(current, Same(current, protection) ? null : protection,
            candidates.OfType<string>().Where(path => !Same(path, current) && !Same(path, protection))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

    internal VersionQueue Promote(string candidate, bool currentUsable, bool protectionUsable) =>
        Same(Current, candidate) ? this : Change(candidate,
            currentUsable ? Current : protectionUsable ? Protected : null, [Current, Protected, .. Pool]);

    internal VersionQueue Recover() => Change(Protected!, null, [Current, .. Pool]);
}

internal sealed record VersionProbe(CubeMxInstallation? Installation, PatchInspection? Patch,
    RunningState Running, string? Failure)
{
    internal bool CanUse => Installation is not null && Failure is null
        && CubeMxCompatibility.Evaluate(Installation).Level == CompatibilityLevel.Verified
        && Patch?.State == LocalizationState.Installed && Running == RunningState.Stopped;

    internal static VersionProbe Read(string path, InstallationDetector detector, PatchStateInspector inspector,
        ProcessStateService processes)
    {
        try
        {
            foreach (var part in new[] { PatcherPaths.ExecutableName, PatcherPaths.IniName,
                @"jre\bin\javaw.exe", @"db\mcu\families.xml" })
            {
                try
                {
                    if ((File.GetAttributes(Path.Combine(path, part)) & FileAttributes.Directory) != 0)
                        return new(null, null, RunningState.Unknown, $"关键文件不可用：{part}");
                }
                catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    return new(null, null, RunningState.Unknown, $"缺少关键文件：{part}");
                }
            }

            var installation = detector.DetectManualPath(path).Installation;
            if (installation is null) return new(null, null, RunningState.Unknown, null);
            var patch = inspector.Inspect(installation);
            var running = processes.GetState(installation);
            var failure = CubeMxCompatibility.GetApplyBlockReason(installation);
            // An unreadable INI and a deliberately disabled/outdated patch are not proof that the installation failed.
            if (failure is null && (patch.State == LocalizationState.Conflict ||
                (patch.State == LocalizationState.Damaged && patch.HasManagedIniLine)))
                failure = patch.Message;
            return new(installation, patch, running, failure);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            AppLog.Write("WARN", $"无法复检 CubeMX 目录：{ex.Message}");
            return new(null, null, RunningState.Unknown, null);
        }
    }
}
