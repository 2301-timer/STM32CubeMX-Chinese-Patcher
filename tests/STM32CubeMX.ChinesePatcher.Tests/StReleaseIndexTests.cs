using System.IO.Compression;
using System.Xml;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class StReleaseIndexTests
{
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
        await notice.CheckAsync(default, _ => Task.FromResult(new Version(6, 19, 0)));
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
        await reopened.CheckAsync(default, _ => Task.FromResult(new Version(6, 19, 0)));
        Assert.IsFalse(reopened.Unread);
        await reopened.CheckAsync(default, _ => Task.FromResult(new Version(6, 20, 0)));
        Assert.IsTrue(reopened.Unread);
        StringAssert.Contains(reopened.Summary, "6.20.0");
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
        var pending = notice.CheckAsync(default, _ => response.Task);
        notice.SetViewing(true);
        if (!stayOpen) notice.SetViewing(false);
        response.SetResult(new Version(6, 19, 0));
        await pending;
        Assert.AreEqual(!stayOpen, notice.Unread);
    }

    [TestMethod]
    public async Task NetworkFailureDoesNotSignalUpgrade()
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.18.0-RC3");
        await notice.CheckAsync(default, _ => throw new IOException("offline"));
        Assert.IsFalse(notice.Unread);
        StringAssert.Contains(notice.Summary, "无法获取");
    }
}
