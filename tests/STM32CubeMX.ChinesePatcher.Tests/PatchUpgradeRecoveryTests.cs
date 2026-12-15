using System.Text;
using System.Text.Json;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class PatchUpgradeRecoveryTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 8, 10, 12, 0, 0, TimeSpan.FromHours(8));

    [TestMethod]
    public void JsonPatcherSettingsStore_DefaultSettingsPath_UsesExistingLocalAppDataDirectory()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "STM32CubeMX-Chinese-Patcher",
            "settings.json");

        Assert.AreEqual(expected, JsonPatcherSettingsStore.DefaultSettingsPath);
    }

    [TestMethod]
    public void JsonPatcherSettingsStore_SaveAndLoad_NormalizesPathVersionAndClearsOnNull()
    {
        var directory = CreateTempSettingsDirectory();
        var settingsPath = Path.Combine(directory, "settings.json");
        try
        {
            using var install = new TempCubeMxFixture();
            var store = new JsonPatcherSettingsStore(settingsPath);

            store.Save(new PatcherSettings(
                1,
                new LastAppliedPatchRecord(install.RootPath + Path.DirectorySeparatorChar, " >6.18.1-RC2 ", FixedNow)));

            var loaded = store.Load();
            Assert.IsNotNull(loaded.LastApplied);
            Assert.AreEqual(install.RootPath, loaded.LastApplied.RootPath);
            Assert.AreEqual("6.18.1-RC2", loaded.LastApplied.Version);
            Assert.AreEqual(FixedNow, loaded.LastApplied.AppliedAt);
            Assert.HasCount(0, Directory.GetFiles(directory, "*.tmp"));

            store.Save(PatcherSettings.Empty);
            var cleared = store.Load();
            Assert.IsNull(cleared.LastApplied);
        }
        finally
        {
            DeleteDirectoryIfExists(directory);
        }
    }

    [TestMethod]
    public void JsonPatcherSettingsStore_Load_ReturnsEmptyWhenMissingCorruptOrUnsupported()
    {
        var directory = CreateTempSettingsDirectory();
        var settingsPath = Path.Combine(directory, "settings.json");
        try
        {
            var warnings = new List<string>();
            var store = new JsonPatcherSettingsStore(settingsPath, warnings.Add);
            Assert.IsNull(store.Load().LastApplied);
            Assert.HasCount(0, warnings);

            File.WriteAllText(settingsPath, "{broken", Encoding.UTF8);
            Assert.IsNull(store.Load().LastApplied);
            Assert.HasCount(1, warnings);

            File.WriteAllText(
                settingsPath,
                JsonSerializer.Serialize(new
                {
                    formatVersion = 2,
                    lastApplied = new
                    {
                        rootPath = @"C:\STM32CubeMX",
                        version = "6.18.1-RC2",
                        appliedAt = FixedNow
                    }
                }),
                Encoding.UTF8);
            Assert.IsNull(store.Load().LastApplied);

            File.WriteAllText(
                settingsPath,
                JsonSerializer.Serialize(new
                {
                    formatVersion = 1,
                    lastApplied = new
                    {
                        rootPath = "   ",
                        version = "6.18.1-RC2",
                        appliedAt = FixedNow
                    }
                }),
                Encoding.UTF8);
            Assert.IsNull(store.Load().LastApplied);
        }
        finally
        {
            DeleteDirectoryIfExists(directory);
        }
    }

    [TestMethod]
    [DataRow("6.16.0-RC4", "6.17.0")]
    [DataRow("6.18.0-RC3", "6.18.0")]
    [DataRow("6.18.0-RC2", "6.18.0-RC10")]
    [DataRow("6.18.1-RC2", "6.19.0-RC3")]
    [DataRow("6.19.0-RC3", "6.20.0")]
    [DataRow(">6.18.1-RC2", "6.19.0")]
    public void Evaluate_ReturnsRecoveryAvailableWhenSamePathUpgradedAndPatchCleared(
        string previousVersion,
        string currentVersion)
    {
        using var install = new TempCubeMxFixture();
        var installation = install.Installation() with { Version = currentVersion };
        var inspection = new PatchInspection(LocalizationState.NotInstalled, "尚未安装汉化。", false, false);
        var lastApplied = new LastAppliedPatchRecord(
            install.RootPath.ToUpperInvariant() + Path.DirectorySeparatorChar,
            previousVersion,
            FixedNow);

        var assessment = PatchUpgradeRecovery.Evaluate(installation, inspection, lastApplied);

        Assert.IsTrue(assessment.IsRecoveryAvailable);
        Assert.AreEqual(FileVersionSource.NormalizeVersion(previousVersion), assessment.PreviousVersion);
        Assert.AreEqual(FileVersionSource.NormalizeVersion(currentVersion), assessment.CurrentVersion);
        StringAssert.Contains(assessment.Message, assessment.PreviousVersion!);
        StringAssert.Contains(assessment.Message, assessment.CurrentVersion!);
        StringAssert.Contains(assessment.Message, "一键恢复");
    }

    [TestMethod]
    public void Evaluate_ReturnsRecoveryAvailableWhenUpgradeOverwritesIniOnly()
    {
        using var install = new TempCubeMxFixture();
        var installation = install.Installation() with { Version = "6.19.0-RC3" };
        var lastApplied = new LastAppliedPatchRecord(install.RootPath, "6.18.1-RC2", FixedNow);

        var retainedPayloadInspection = new PatchInspection(
            LocalizationState.NotInstalled,
            "汉化已回退，载荷保留。",
            false,
            true);
        var legacyPayloadInspection = new PatchInspection(
            LocalizationState.NeedsUpdate,
            "汉化载荷与当前工具版本不一致。",
            false,
            false);

        Assert.IsTrue(PatchUpgradeRecovery.Evaluate(installation, retainedPayloadInspection, lastApplied).IsRecoveryAvailable);
        Assert.IsTrue(PatchUpgradeRecovery.Evaluate(installation, legacyPayloadInspection, lastApplied).IsRecoveryAvailable);
    }

    [TestMethod]
    [DataRow("6.19.0-RC3", "6.19.0-RC3")]
    [DataRow("6.19.0", "6.19.0.0")]
    [DataRow("6.19.0", "6.19.0-RC3")]
    [DataRow("6.19.0-RC3", "6.18.1-RC2")]
    [DataRow("6.18.1-RC2", "未知")]
    [DataRow("6.18.1-RC2", "6.19.0-unknown")]
    [DataRow("6.18.1-RC2", "6.19.0-RC")]
    [DataRow("未知", "6.19.0-RC3")]
    public void Evaluate_ReturnsNoneWhenVersionIsNotUpgradedOrUnknown(
        string previousVersion,
        string currentVersion)
    {
        using var install = new TempCubeMxFixture();
        var installation = install.Installation() with { Version = currentVersion };
        var inspection = new PatchInspection(LocalizationState.NotInstalled, "尚未安装汉化。", false, false);
        var lastApplied = new LastAppliedPatchRecord(install.RootPath, previousVersion, FixedNow);

        var assessment = PatchUpgradeRecovery.Evaluate(installation, inspection, lastApplied);

        Assert.IsFalse(assessment.IsRecoveryAvailable);
    }

    [TestMethod]
    public void Evaluate_ReturnsNoneForDifferentPathInstalledConflictOrReadFailure()
    {
        using var install = new TempCubeMxFixture();
        using var otherInstall = new TempCubeMxFixture();
        var installation = install.Installation() with { Version = "6.19.0-RC3" };
        var samePathRecord = new LastAppliedPatchRecord(install.RootPath, "6.18.1-RC2", FixedNow);
        var otherPathRecord = new LastAppliedPatchRecord(otherInstall.RootPath, "6.18.1-RC2", FixedNow);
        var notInstalled = new PatchInspection(LocalizationState.NotInstalled, "尚未安装汉化。", false, false);

        Assert.IsFalse(PatchUpgradeRecovery.Evaluate(installation, notInstalled, null).IsRecoveryAvailable);
        Assert.IsFalse(PatchUpgradeRecovery.Evaluate(installation, notInstalled, otherPathRecord).IsRecoveryAvailable);
        Assert.IsFalse(PatchUpgradeRecovery.Evaluate(
            installation,
            new PatchInspection(LocalizationState.Installed, "当前版本已汉化。", true, true),
            samePathRecord).IsRecoveryAvailable);
        Assert.IsFalse(PatchUpgradeRecovery.Evaluate(
            installation,
            new PatchInspection(LocalizationState.NeedsUpdate, "汉化载荷与当前工具版本不一致。", true, false),
            samePathRecord).IsRecoveryAvailable);
        Assert.IsFalse(PatchUpgradeRecovery.Evaluate(
            installation,
            new PatchInspection(LocalizationState.Conflict, "检测到外部 -javaagent 冲突。", false, false),
            samePathRecord).IsRecoveryAvailable);
        Assert.IsFalse(PatchUpgradeRecovery.Evaluate(
            installation,
            new PatchInspection(LocalizationState.Damaged, "读取汉化状态失败：denied", false, false),
            samePathRecord).IsRecoveryAvailable);
    }

    private static string CreateTempSettingsDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "STM32CubeMX-Chinese-Patcher.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectoryIfExists(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
