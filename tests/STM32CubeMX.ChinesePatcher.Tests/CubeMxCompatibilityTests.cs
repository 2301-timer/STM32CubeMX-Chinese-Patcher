using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class CubeMxCompatibilityTests
{
    [TestMethod]
    [DataRow("6.16.0-RC4")]
    [DataRow(">6.16.0-RC4")]
    [DataRow("6.17.0")]
    [DataRow("6.18.0")]
    [DataRow("6.18.0-RC3")]
    [DataRow("6.18.1-RC2")]
    [DataRow("6.19.0-RC3")]
    [DataRow(" >6.19.0-rc3 ")]
    public void SupportsCubeMxVersion_AcceptsValidatedReleaseLines(string version)
    {
        Assert.IsTrue(CubeMxCompatibility.SupportsCubeMxVersion(version));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("未知")]
    [DataRow("6.15.1")]
    [DataRow("6.16.0")]
    [DataRow("6.16.999")]
    [DataRow("6.18.0-RC2")]
    [DataRow("6.18.1")]
    [DataRow("6.18.1-RC3")]
    [DataRow("6.18.2")]
    [DataRow("6.18.99")]
    [DataRow("6.19.0")]
    [DataRow("6.19.0-RC2")]
    [DataRow("6.19.0-RC30")]
    [DataRow("6.19.1-RC3")]
    [DataRow("7.0.0")]
    [DataRow("6.x")]
    public void SupportsCubeMxVersion_RejectsUnverifiedVersions(string? version)
    {
        Assert.IsFalse(CubeMxCompatibility.SupportsCubeMxVersion(version));
    }

    [TestMethod]
    [DataRow("21")]
    [DataRow("21.0.10")]
    [DataRow("21-ea")]
    [DataRow("22+35")]
    public void SupportsJavaVersion_AcceptsJava21OrLater(string version)
    {
        Assert.IsTrue(CubeMxCompatibility.SupportsJavaVersion(version));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("未知")]
    [DataRow("17.0.12")]
    [DataRow("1.8.0_451")]
    public void SupportsJavaVersion_RejectsOlderOrUnknownVersions(string? version)
    {
        Assert.IsFalse(CubeMxCompatibility.SupportsJavaVersion(version));
    }

    [TestMethod]
    public void Evaluate_ReturnsVerifiedForValidatedCubeMxAndJava21()
    {
        using var install = new TempCubeMxFixture();
        var installation = install.Installation("21.0.10") with { Version = CubeMxCompatibility.LatestValidatedVersion };
        var inspection = new PatchInspection(LocalizationState.NotInstalled, "尚未安装汉化。", false, false);

        var assessment = CubeMxCompatibility.Evaluate(installation, RunningState.Stopped, inspection);

        Assert.AreEqual(CompatibilityLevel.Verified, assessment.Level);
        Assert.IsTrue(assessment.IsVerifiedVersion);
        Assert.IsTrue(assessment.IsJavaSupported);
        Assert.IsTrue(assessment.CanApply);
        Assert.IsNull(CubeMxCompatibility.GetApplyBlockReason(installation));
        Assert.IsNull(CubeMxCompatibility.GetApplyBlockReason(installation, RunningState.Stopped, inspection));
    }

    [TestMethod]
    [DataRow("6.20.0")]
    [DataRow("7.0.0-RC1")]
    [DataRow("未知")]
    public void Evaluate_ReturnsUnverifiedAllowedForNewerOrUnknownCubeMxWithJava21(string version)
    {
        using var install = new TempCubeMxFixture();
        var installation = install.Installation("21.0.10") with { Version = version };
        var inspection = new PatchInspection(LocalizationState.NotInstalled, "尚未安装汉化。", false, false);

        var assessment = CubeMxCompatibility.Evaluate(installation, RunningState.Stopped, inspection);

        Assert.AreEqual(CompatibilityLevel.UnverifiedAllowed, assessment.Level);
        Assert.IsFalse(assessment.IsVerifiedVersion);
        Assert.IsTrue(assessment.IsJavaSupported);
        Assert.IsTrue(assessment.CanApply);
        Assert.AreEqual(CubeMxCompatibility.UnverifiedAllowedMessage, assessment.Message);
        Assert.IsNull(CubeMxCompatibility.GetApplyBlockReason(installation));
        Assert.IsNull(CubeMxCompatibility.GetApplyBlockReason(installation, RunningState.Stopped, inspection));
    }

    [TestMethod]
    [DataRow("17.0.12")]
    [DataRow("未知")]
    public void GetApplyBlockReason_ExplainsUnsupportedJavaWithoutSensitivePaths(string javaVersion)
    {
        using var install = new TempCubeMxFixture();
        var installation = install.Installation(javaVersion) with { Version = "6.19.0-RC3" };

        var assessment = CubeMxCompatibility.Evaluate(installation);
        var reason = CubeMxCompatibility.GetApplyBlockReason(installation);

        Assert.AreEqual(CompatibilityLevel.Blocked, assessment.Level);
        Assert.IsTrue(assessment.IsVerifiedVersion);
        Assert.IsFalse(assessment.IsJavaSupported);
        Assert.IsFalse(assessment.CanApply);
        Assert.IsNotNull(reason);
        StringAssert.Contains(reason, "JRE 21");
        StringAssert.Contains(reason, "仍可回退");
        Assert.IsFalse(reason.Contains(install.RootPath, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void Evaluate_BlocksWhenRunningOrConflictEvenForValidatedOrUnverifiedVersion()
    {
        using var install = new TempCubeMxFixture();
        var verifiedInstallation = install.Installation("21.0.10") with { Version = "6.19.0-RC3" };
        var unverifiedInstallation = install.Installation("21.0.10") with { Version = "6.20.0" };
        var cleanInspection = new PatchInspection(LocalizationState.NotInstalled, "尚未安装汉化。", false, false);
        var conflictInspection = new PatchInspection(
            LocalizationState.Conflict,
            "检测到非本工具管理的外部 -javaagent 启动项冲突，已禁用汉化。",
            true,
            false);

        var runningAssessment = CubeMxCompatibility.Evaluate(
            verifiedInstallation,
            RunningState.Running,
            cleanInspection);
        var unknownAssessment = CubeMxCompatibility.Evaluate(
            unverifiedInstallation,
            RunningState.Unknown,
            cleanInspection);
        var conflictAssessment = CubeMxCompatibility.Evaluate(
            unverifiedInstallation,
            RunningState.Stopped,
            conflictInspection);

        Assert.AreEqual(CompatibilityLevel.Blocked, runningAssessment.Level);
        Assert.IsFalse(runningAssessment.CanApply);
        StringAssert.Contains(runningAssessment.Message, "正在运行");

        Assert.AreEqual(CompatibilityLevel.Blocked, unknownAssessment.Level);
        Assert.IsFalse(unknownAssessment.CanApply);
        StringAssert.Contains(unknownAssessment.Message, "无法确认 STM32CubeMX");

        Assert.AreEqual(CompatibilityLevel.Blocked, conflictAssessment.Level);
        Assert.IsFalse(conflictAssessment.CanApply);
        StringAssert.Contains(conflictAssessment.Message, "-javaagent");
    }
}
