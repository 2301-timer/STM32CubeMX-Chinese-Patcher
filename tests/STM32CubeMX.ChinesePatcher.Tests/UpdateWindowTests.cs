using System.Security.Cryptography;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Models;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class UpdateWindowTests
{
    [TestMethod]
    public async Task Constructors_LoadBindingsWithoutErrors()
    {
        using var fixture = new TempCubeMxFixture();
        var notice = new CubeMxReleaseNotice(fixture.RootPath);
        notice.SetInstalled("6.18.0-RC3");
        await notice.CheckAsync(default, _ => Task.FromResult(new Version(6, 19, 0)), StReleaseIndexTests.Supported);
        Exception? threadException = null;
        string phase = "初始化";
        var thread = new Thread(() =>
        {
            try
            {
                var application = new Application();
                application.Resources.Source = new Uri("/STM32CubeMX-Chinese-Patcher;component/LauncherResources.xaml", UriKind.Relative);
                application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                application.DispatcherUnhandledException += (_, args) =>
                {
                    threadException = args.Exception;
                    args.Handled = true;
                    application.Shutdown(1);
                };
                using var viewModel = new UpdateViewModel(new FakeUpdateService(), CreateRelease());
                var window = new UpdateWindow(new FakeUpdateService(), viewModel);
                window.Show();
                window.UpdateLayout();
                window.Close();

                var aboutViewModel = new AboutViewModel(
                    new FakeUpdateService(),
                    new Version(1, 2, 3));
                var aboutWindow = new AboutWindow(
                    aboutViewModel,
                    (_, _) => { });
                aboutWindow.Show();
                aboutWindow.UpdateLayout();
                aboutWindow.Close();

                var mainWindow = new MainWindow(
                    CreateMainViewModel(notice, fixture.RootPath),
                    new FakeUpdateService(),
                    new Version(1, 2, 3));
                mainWindow.Show();
                mainWindow.UpdateLayout();
                var launchButton = (Button)mainWindow.FindName("LaunchButton");
                Assert.AreSame(((MainViewModel)mainWindow.DataContext).LaunchCommand, launchButton.Command);
                Assert.IsFalse(launchButton.IsEnabled);
                var aboutButton = (Button)mainWindow.FindName("AboutButton");
                Assert.IsNotNull(aboutButton.ContextMenu);
                Assert.HasCount(2, aboutButton.ContextMenu.Items);
                Assert.AreEqual("关于本软件", ((MenuItem)aboutButton.ContextMenu.Items[0]).Header);
                Assert.AreEqual("检查启动器更新", ((MenuItem)aboutButton.ContextMenu.Items[1]).Header);

                var badge = (Border)mainWindow.FindName("CubeMxReleaseBadge");
                Assert.IsTrue(badge.IsVisible);
                phase = "打开 CubeMX 更新窗口";
                using var client = new HttpClient();
                var cache = Directory.CreateDirectory(Path.Combine(fixture.RootPath, "zip-cache")).FullName;
                var bytes = Encoding.UTF8.GetBytes("test package");
                var package = CubeMxUpdatePackage.Windows619 with { Size = bytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)) };
                var service = new CubeMxUpdatePackageService(client, package, cache);
                var packageWindow = new CubeMxPackageWindow((MainViewModel)mainWindow.DataContext, service) { Owner = mainWindow };
                var frame = new System.Windows.Threading.DispatcherFrame();
                packageWindow.ContentRendered += (_, _) => frame.Continue = false;
                packageWindow.Show();
                System.Windows.Threading.Dispatcher.PushFrame(frame);
                if (threadException is not null) return;
                phase = "检查 CubeMX 更新窗口";
                Assert.IsTrue(packageWindow.IsVisible);
                Assert.IsTrue(packageWindow.FindName("RetryButton") is Button { IsEnabled: true });
                var download = (Button)packageWindow.FindName("DownloadButton");
                Assert.AreEqual("下载新版本", download.Content);
                Assert.AreEqual(Dock.Right, DockPanel.GetDock(download));
                Assert.IsTrue(download.IsVisible && download.IsEnabled, "6.18 + 受支持的 6.19 + 空缓存应可下载");
                notice.SetInstalled("6.19.0-RC3");
                Assert.IsFalse(download.IsVisible, "已是最新构建时不应显示下载");
                StringAssert.Contains(notice.Summary, "当前已是最新版本");
                notice.SetInstalled("6.18.0-RC3");
                Assert.IsTrue(packageWindow.FindName("ReturnButton") is Button { Visibility: Visibility.Collapsed, Content: "切换为当前版本" });
                Assert.IsTrue(packageWindow.FindName("TestButton") is Button { Content: "测试下载（不保留）" });
                packageWindow.Close();
                Assert.AreEqual(Visibility.Collapsed, badge.Visibility);

                phase = "核对已缓存 ZIP";
                File.WriteAllBytes(Path.Combine(cache, package.FileName), bytes);
                var cachedWindow = new CubeMxPackageWindow((MainViewModel)mainWindow.DataContext, service) { Owner = mainWindow };
                var cacheFrame = new System.Windows.Threading.DispatcherFrame();
                var cacheTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                var deadline = DateTime.UtcNow.AddSeconds(3);
                var locate = (Button)cachedWindow.FindName("LocateZipButton");
                cacheTimer.Tick += (_, _) => { if (locate.IsVisible || DateTime.UtcNow >= deadline) cacheFrame.Continue = false; };
                cachedWindow.Show();
                cacheTimer.Start();
                try { System.Windows.Threading.Dispatcher.PushFrame(cacheFrame); }
                finally { cacheTimer.Stop(); }
                Assert.IsTrue(locate.IsVisible && locate.IsEnabled, "已有校验通过的 ZIP 应可定位");
                Assert.IsFalse(((Button)cachedWindow.FindName("DownloadButton")).IsVisible);
                cachedWindow.Close();

                var visibleUpdateWindowCount = -1;
                phase = "打开启动器更新窗口";
                mainWindow.Dispatcher.BeginInvoke(() =>
                {
                    mainWindow.ShowUpdateWindow(mainWindow, CreateRelease());
                    var updateWindows = Application.Current.Windows
                        .OfType<UpdateWindow>()
                        .Where(candidate => candidate.IsVisible)
                        .ToArray();
                    visibleUpdateWindowCount = updateWindows.Length;
                    updateWindows[0].Close();
                });
                mainWindow.ShowUpdateWindow(mainWindow, CreateRelease());

                Assert.AreEqual(1, visibleUpdateWindowCount);
                Assert.IsFalse(mainWindow.IsUpdateWindowOpen);
                mainWindow.Close();
                application.Shutdown();
            }
            catch (Exception exception)
            {
                threadException = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(8)), $"更新窗口构造测试超时：{phase}。{threadException}");

        Assert.IsNull(threadException, threadException?.ToString());
    }

    private static MainViewModel CreateMainViewModel(CubeMxReleaseNotice notice, string installationPath)
    {
        var payloadProvider = new FakePayloadProvider();
        var processStateService = new ProcessStateService(
            new FakeProcessSource(new ProcessQueryResult(true, [])));
        var stateInspector = new PatchStateInspector(payloadProvider);
        var patchService = new PatchService(
            payloadProvider,
            processStateService,
            stateInspector,
            new FixedClock(new DateTimeOffset(2026, 8, 13, 0, 0, 0, TimeSpan.Zero)));
        return new MainViewModel(
            new InstallationDetector(
                new FakeEnvironmentSource { Handler = _ => installationPath },
                new FakeRegistrySource(),
                new FakeVersionSource { ProductVersion = "6.18.0-RC3" },
                []),
            processStateService,
            stateInspector,
            new OperationCoordinator(patchService)) { ReleaseNotice = notice };
    }

    private static UpdateRelease CreateRelease()
    {
        const string packageName = "STM32CubeMX-Chinese-Patcher-v1.1.0-win-x64.exe";
        return new UpdateRelease(
            new Version(1, 1, 0),
            "1.1.0",
            "修复问题",
            new Uri("https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/tag/v1.1.0"),
            new UpdatePackage(
                packageName,
                1024,
                new Uri(
                    "https://github.com/Ariember/STM32CubeMX-Chinese-Patcher/releases/download/v1.1.0/"
                    + packageName),
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("package")))));
    }

    private sealed class FakeUpdateService : IUpdateService
    {
        public Task<UpdateRelease?> CheckForUpdateAsync(
            Version currentVersion,
            CancellationToken cancellationToken = default) => Task.FromResult<UpdateRelease?>(null);

        public Task<string> DownloadUpdateAsync(
            UpdateRelease release,
            IProgress<UpdateDownloadProgress>? progress = null,
            CancellationToken cancellationToken = default) => Task.FromResult("update.exe");

        public void LaunchUpdate(string packagePath)
        {
        }
    }
}
