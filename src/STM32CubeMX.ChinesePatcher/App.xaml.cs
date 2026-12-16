using System.Configuration;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private AppServices? _services;
    private LauncherInstance? _instance;
    private readonly CancellationTokenSource _shutdownCancellation = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.FirstOrDefault() == "--elevated-worker")
        {
            if (e.Args.Length != 2)
            {
                Shutdown(2);
                return;
            }
            _services = new AppServices();
            var exitCode = await OperationCoordinator.RunWorkerAsync(
                e.Args[1],
                _services.PatchService);
            Shutdown(exitCode);
            return;
        }

        DispatcherUnhandledException += HandleDispatcherException;
        _instance = LauncherInstance.ForCurrentUser();
        if (e.Args is [LauncherInstance.UpdateHandoff])
        {
            var wait = Stopwatch.StartNew();
            while (!_instance.TryAcquire() && wait.Elapsed < TimeSpan.FromSeconds(8))
            {
                await Task.Delay(100);
            }
        }
        if (!_instance.TryAcquire())
        {
            Shutdown();
            return;
        }

        var token = _shutdownCancellation.Token;
        _services = new AppServices();
        var viewModel = new MainViewModel(
            _services.InstallationDetector,
            _services.ProcessStateService,
            _services.StateInspector,
            _services.OperationCoordinator,
            _services.SettingsStore,
            _services.Clock,
            installationPreference: new InstallationPreference());
        var currentVersion = Assembly.GetExecutingAssembly().GetName().Version
            ?? new Version(1, 0, 0);
        var window = new MainWindow(viewModel, _services.UpdateService, currentVersion);
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        AppLog.Write("INFO", $"启动器界面已启动：{viewModel.AppVersion}（PID {Environment.ProcessId}）。");
        window.Show();
        await viewModel.InitializeAsync();
        if (!token.IsCancellationRequested && window.IsVisible)
            _ = viewModel.ReleaseNotice.CheckAsync(token);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shutdownCancellation.Cancel();
        _shutdownCancellation.Dispose();
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private static void HandleDispatcherException(
        object sender,
        DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        AppLog.Write("FATAL", eventArgs.Exception.Message);
        MessageBox.Show(
            $"发生未处理错误：{eventArgs.Exception.Message}\n\n日志：{AppLog.LogPath}",
            "STM32CubeMX 汉化工具",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        eventArgs.Handled = true;
    }
}

