using System.IO.Compression;
using System.Xml;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class StReleaseIndexTests
{
    internal static Task<UpstreamCompatibility> Supported(CancellationToken _) =>
        Task.FromResult(UpstreamCompatibility.Parse("v1.2.0", "| 已验证的 STM32CubeMX | `6.19.0-RC3`、`6.20.0` |"));

    [TestMethod]
    public void StableTagMustComeFromOriginalRepository()
    {
        const string root = "https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/tag/";
        Assert.AreEqual("v1.1.0", UpstreamCompatibility.ParseTag(new Uri(root + "v1.1.0")));
        Assert.ThrowsExactly<InvalidDataException>(() => UpstreamCompatibility.ParseTag(new Uri(root + "v1.1.0-beta")));
        Assert.ThrowsExactly<InvalidDataException>(() => UpstreamCompatibility.ParseTag(new Uri(root.Replace("Ariember", "Other") + "v1.1.0")));
    }

    [TestMethod]
    [DataRow("6.18.1-RC2")]
    [DataRow("6.19.0-RC2")]
    [DataRow("6.19.0")]
    [DataRow("6.19.1-RC3")]
    [DataRow("6.20.0-RC1")]
    [DataRow("仅允许尝试")]
    [DataRow("offline")]
    public async Task NoBadgeOrRecommendationUntilMatchingSupportIsConfirmed(string build)
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.18.0-RC3");
        notice.SetViewing(true);
        static Task<Version> Latest(CancellationToken _) => Task.FromResult(new Version(6, 19, 0));
        await notice.CheckAsync(default, Latest, _ => build == "offline" ? throw new IOException("offline") :
            Task.FromResult(UpstreamCompatibility.Parse("v1.1.0", $"| 已验证的 STM32CubeMX | `{build}` |\n正文提到 6.19.0-RC3")));
        notice.SetViewing(false);
        Assert.IsFalse(notice.Unread);
        Assert.IsFalse(notice.CanRecommendPackage);
        StringAssert.Contains(notice.Summary, "暂不推荐更新");
        await notice.CheckAsync(default, Latest, Supported);
        Assert.IsTrue(notice.Unread);
        Assert.IsTrue(notice.CanRecommendPackage);
    }

    [TestMethod]
    public async Task StReleaseAheadOfUpstreamWaitsForSupportBeforeShowingBadge()
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.19.0-RC3");
        static Task<Version> Latest(CancellationToken _) => Task.FromResult(new Version(6, 20, 0));
        await notice.CheckAsync(default, Latest, _ => Task.FromResult(UpstreamCompatibility.Parse("v1.1.0",
            "| 已验证的 STM32CubeMX | `6.19.0-RC3`、`6.20.0-RC1` |")));
        Assert.IsFalse(notice.Unread);
        StringAssert.Contains(notice.CompatibilityStatus, "未确认构建 6.20.0");
        await notice.CheckAsync(default, Latest, Supported);
        Assert.IsTrue(notice.Unread);
        Assert.IsFalse(notice.CanRecommendPackage);
        StringAssert.Contains(notice.CompatibilityStatus, "本地补丁尚未验证");
    }

    [TestMethod]
    [DataRow("  > 6.19.0-rc2 ", true)]
    [DataRow("6.19.0-RC3", false)]
    [DataRow("6.19.0-RC10", false)]
    [DataRow("6.19.0", false)]
    [DataRow("6.19.0-beta", false)]
    public async Task KnownWindowsPackageComparesCompleteBuilds(string installed, bool badge)
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled(installed);
        await notice.CheckAsync(default, _ => Task.FromResult(new Version(6, 19, 0)), Supported);
        Assert.AreEqual(badge, notice.Unread);
        Assert.AreEqual("6.19.0", notice.OfficialStatus);
        StringAssert.Contains(notice.CompatibilityStatus, "6.19.0-RC3");
    }

    private static Version Parse(string xml)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("STMUpdaterDefinitions.xml").Open());
            writer.Write(xml);
        }
        stream.Position = 0;
        return StReleaseIndex.Parse(stream);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("http://mcd.rou.st.com/modules.php?name=mcu")]
    public void ReadsOnlyPublishedWindowsMxReleases(string ns)
    {
        var result = Parse($"""
            <Packages xmlns="{ns}"><SoftUpdates><Software>
            <PackDescription Release="MX.6.19.0" Status="New"><OS Type="win"/></PackDescription>
            <PackDescription Release="MX.6.9.0" Status="Active"><OS Type="win"/></PackDescription>
            <PackDescription Release="MX.6.30.0" Status="Beta"><OS Type="win"/></PackDescription>
            <PackDescription Release="MX.7.0.0" Status="New"><OS Type="mac"/></PackDescription>
            <PackDescription Release="MF.9.0.0" Status="New"><OS Type="win"/></PackDescription>
            </Software></SoftUpdates></Packages>
            """);
        Assert.AreEqual(new Version(6, 19, 0), result);
    }

    [TestMethod]
    public void RejectsInvalidAndUnsafeMetadata()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => Parse("<Packages/>"));
        Assert.ThrowsExactly<XmlException>(() => Parse("<!DOCTYPE Packages><Packages/>"));
    }

    [TestMethod]
    public async Task SeenReleaseSurvivesRestartAndLaterReleaseAlertsAgain()
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        await notice.CheckAsync(default, _ => Task.FromResult(new Version(6, 19, 0)), Supported);
        Assert.IsFalse(notice.Unread);
        notice.SetInstalled("6.19.0-RC3");
        Assert.IsFalse(notice.Unread);
        notice.SetInstalled("6.18.0-RC3");
        Assert.IsTrue(notice.Unread);
        notice.SetViewing(true);
        Assert.IsFalse(notice.Unread);
        notice.SetViewing(false);
        var reopened = new CubeMxReleaseNotice(fixture.RootPath);
        reopened.SetInstalled("6.18.0-RC3");
        await reopened.CheckAsync(default, _ => Task.FromResult(new Version(6, 19, 0)), Supported);
        Assert.IsFalse(reopened.Unread);
        await reopened.CheckAsync(default, _ => Task.FromResult(new Version(6, 20, 0)), Supported);
        Assert.IsTrue(reopened.Unread);
        StringAssert.Contains(reopened.OfficialStatus, "6.20.0");
        StringAssert.Contains(reopened.Summary, "固定版本");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LateResponseCountsAsViewedOnlyWhileWindowStillOpen(bool stayOpen)
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.18.0-RC3");
        var response = new TaskCompletionSource<Version>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = notice.CheckAsync(default, _ => response.Task, Supported);
        notice.SetViewing(true);
        if (!stayOpen) notice.SetViewing(false);
        response.SetResult(new Version(6, 19, 0));
        await pending;
        Assert.AreEqual(!stayOpen, notice.Unread);
    }

    [TestMethod]
    public async Task ManualRetryDoesNotRaceAnOutstandingCheck()
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.18.0-RC3");
        var response = new TaskCompletionSource<Version>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = notice.CheckAsync(default, _ => response.Task, Supported);
        Assert.IsFalse(notice.CanCheck);
        var duplicates = 0;
        await notice.CheckAsync(default, _ => { Interlocked.Increment(ref duplicates); return Task.FromResult(new Version(6, 20, 0)); }, Supported);
        response.SetResult(new Version(6, 19, 0));
        await first;
        Assert.AreEqual(0, duplicates);
        Assert.IsTrue(notice.CanCheck);
        Assert.IsTrue(notice.CanRecommendPackage);
    }

    [TestMethod]
    public async Task NetworkFailureDoesNotSignalUpgrade()
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.18.0-RC3");
        await notice.CheckAsync(default, _ => throw new IOException("offline"), Supported);
        Assert.IsFalse(notice.Unread);
        StringAssert.Contains(notice.OfficialStatus, "无法获取");
        StringAssert.Contains(notice.CompatibilityStatus, "v1.2.0");
        StringAssert.Contains(notice.Summary, "暂不推荐更新");
    }
}
