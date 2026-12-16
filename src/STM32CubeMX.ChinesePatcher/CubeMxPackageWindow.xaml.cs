using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Win32;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher;

public partial class CubeMxPackageWindow : Window
{
    private readonly CubeMxUpdatePackageService _service;
    private CancellationTokenSource? _operation;
    private readonly CancellationTokenSource _closed = new();
    private bool _reviewing;
    private string? _verifiedPath;
    private CubeMxUpdateCheck? _check;
    private readonly MainViewModel _viewModel;
    private string? _extraParent;
    internal string? RequestedPath { get; private set; }
    internal string? ExpectedVersion { get; private set; }
    internal bool UseProtection { get; private set; }
    internal bool SetProtection { get; private set; }

    internal CubeMxPackageWindow(MainViewModel viewModel, CubeMxUpdatePackageService? service = null)
    {
        _viewModel = viewModel;
        _service = service ?? CubeMxUpdatePackageService.CreateDefault();
        InitializeComponent();
        DataContext = viewModel.ReleaseNotice;
        ContentRendered += (_, _) => viewModel.ReleaseNotice.SetViewing(IsVisible);
        viewModel.ReleaseNotice.PropertyChanged += NoticeChanged;
        Closed += (_, _) =>
        {
            viewModel.ReleaseNotice.PropertyChanged -= NoticeChanged;
            viewModel.ReleaseNotice.SetViewing(false);
            _closed.Cancel();
            _closed.Dispose();
        };
        var package = CubeMxUpdatePackage.Windows619;
        PackageTitle.Text = $"ST Windows 更新包 · {package.TargetBuild} · {package.Size / 1048576d:F1} MiB";
        TransferProgress.Maximum = package.Size;
        Loaded += async (_, _) => await RunAsync(async (_, token) =>
        {
            var check = await viewModel.CheckVersionsAsync();
            token.ThrowIfCancellationRequested();
            _check = check;
            SelectedStatus.Text = check.CurrentFailure ?? check.Selected?.Summary ?? "未检测到有效安装";
            SelectedInstallation.Text = check.CurrentPath ?? "—";
            PreviousStatus.Text = check.ProtectedPath is null ? "暂无保护版本。"
                : check.ProtectionUsable ? check.Previous?.Summary ?? "尚未确认"
                : $"未通过复检 · {check.Previous?.Summary ?? "目录不可用"}";
            PreviousPath.Text = check.ProtectedPath ?? "—";
            ReturnButton.Visibility = check.ProtectedPath is not null ? Visibility.Visible : Visibility.Collapsed;
            ReturnButton.IsEnabled = check.ProtectionUsable && (check.CurrentRunning == RunningState.Stopped ||
                check.CurrentFailure is not null && check.CurrentRunning != RunningState.Running);
            ReturnButton.Content = check.ProtectedPath is not null && check.CurrentFailure is not null
                ? "使用保护版本" : "切换为当前版本";

            UpdateAdvice();
            return await _service.FindVerifiedAsync(token);
        }, "正在核对版本和已有 ZIP…");
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) =>
        await _viewModel.ReleaseNotice.CheckAsync(_closed.Token);

    private void NoticeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CubeMxReleaseNotice.CanRecommendPackage)) UpdateAdvice();
    }

    private void UpdateAdvice()
    {
        if (_check is null) return;
        var target = CubeMxUpdatePackage.Windows619.TargetBuild;
        var known = new[] { _check.Automatic, _check.Previous }.Any(pair =>
            string.Equals(pair?.Installation.Version, target, StringComparison.OrdinalIgnoreCase));
        var offerDownload = !known && _viewModel.ReleaseNotice.CanRecommendPackage && _verifiedPath is null;
        DownloadButton.Visibility = offerDownload ? Visibility.Visible : Visibility.Collapsed;
        DownloadButton.IsEnabled = offerDownload && _operation is null;
        LocateZipButton.Visibility = _verifiedPath is null ? Visibility.Collapsed : Visibility.Visible;
        LocateZipButton.IsEnabled = _operation is null;
        Advice.Text = known && _viewModel.ReleaseNotice.CanRecommendPackage
            ? "已有该构建的安装，请先在版本池中核对。" : "ZIP 校验通过后仍需另行安装和验收。";
    }

    private async void SelectExisting_Click(object sender, RoutedEventArgs e)
    {
        if (_reviewing) return;
        var dialog = new OpenFolderDialog { Title = "选择已有的 STM32CubeMX 目录", Multiselect = false };
        if (dialog.ShowDialog(this) == true)
            await ReviewAsync(dialog.FolderName);
    }

    private void Return_Click(object sender, RoutedEventArgs e)
    {
        if (!ReturnButton.IsEnabled || _check?.ProtectedPath is not { } path || _check.Previous is not { } protection) return;
        RequestedPath = path;
        ExpectedVersion = protection.Installation.Version;
        UseProtection = true;
        DialogResult = true;
    }

    private async void ReviewPool_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is InventoryItem item)
            await ReviewAsync(item.PathText);
    }

    private async void ProtectPool_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is InventoryItem item)
            await ReviewAsync(item.PathText, asProtection: true);
    }

    private async Task ReviewAsync(string path, bool asProtection = false)
    {
        if (_reviewing || _check is null) return;
        _reviewing = true;
        try
        {
            if (VersionQueue.Same(path, _check.CurrentPath) || VersionQueue.Same(path, _check.ProtectedPath))
            {
                InventoryStatus.Text = "此目录已在当前或保护位置。";
                return;
            }
            var probe = await _viewModel.ProbeVersionAsync(path);
            if (!IsVisible) return;
            if (probe.CanUse && probe.Installation is { } ready)
            {
                var title = asProtection ? "设为保护版本" : "验收并启用";
                var action = asProtection ? "将它设为保护版本，当前版本不变。" : "将它设为当前版本。";
                if (MessageBox.Show(this, $"{ready.Version}\n{ready.RootPath}\n\n已通过文件、JRE 和汉化检查。请确认你已实际启动此安装并正常退出，再{action}",
                    title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                RequestedPath = ready.RootPath;
                ExpectedVersion = ready.Version;
                SetProtection = asProtection;
                DialogResult = true;
            }
            else if (probe.Installation is { } candidate && probe.Failure is null && probe.Running == RunningState.Stopped &&
                Core.Services.CubeMxCompatibility.SupportsCubeMxVersion(candidate.Version) &&
                probe.Patch?.State is LocalizationState.NotInstalled or LocalizationState.NeedsUpdate)
            {
                if (MessageBox.Show(this, "候选目录尚未启用匹配的汉化。要在主窗口打开此目录以手动维护吗？当前版本和保护版本不变。",
                    "准备候选版本", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                RequestedPath = candidate.RootPath;
                DialogResult = true;
            }
            else InventoryStatus.Text = probe.Failure ?? "候选未通过复检。请核对构建、汉化和运行状态；版本队列不变。";
        }
        finally { _reviewing = false; }
    }

    private async void LocateZip_Click(object sender, RoutedEventArgs e) => await RunAsync(async (_, token) =>
    {
        var path = await _service.FindVerifiedAsync(token);
        token.ThrowIfCancellationRequested();
        if (path is not null)
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "explorer.exe"), $"/select,\"{path}\"") { UseShellExecute = false })?.Dispose();
        return path;
    }, "正在重新核对 ZIP…");

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (!DownloadButton.IsEnabled) return;
        await RunAsync(async (progress, token) => await _service.DownloadAsync(progress, token), "正在检查缓存并连接 ST…");
    }

    private async void Verify_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "选择 ST 6.19.0 Windows 更新包", Filter = "ZIP 更新包 (*.zip)|*.zip" };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        await RunAsync(async (_, token) =>
        {
            await _service.RememberLocalAsync(dialog.FileName, token);
            return dialog.FileName;
        }, "正在校验本地 ZIP…");
    }

    private async void Test_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "将从 ST 重新下载约 649 MiB，校验后自动清除测试文件。已有 ZIP 和续传进度不会改变。继续吗？",
            "测试下载", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        await RunAsync(async (progress, token) =>
        {
            await _service.TestDownloadAsync(progress, token);
            return _verifiedPath;
        }, "正在连接 ST…", test: true);
    }

    private async void Inventory_Expanded(object sender, RoutedEventArgs e) => await ScanAsync();
    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async void ScanFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择包含各版本的父目录", Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        _extraParent = dialog.FolderName;
        await ScanAsync();
    }

    private async Task ScanAsync(IReadOnlyList<InventoryItem>? requested = null)
    {
        if (!InventoryPanel.IsEnabled) return;
        InventoryPanel.IsEnabled = false;
        InventoryStatus.Text = "正在核对主程序、JRE 和芯片数据库…";
        Versions.ItemsSource = null;
        try
        {
            var rows = await _viewModel.ScanVersionsAsync(_extraParent);
            if (!IsVisible) return;
            Versions.ItemsSource = rows;
            InventoryStatus.Text = $"池中 {rows.Count} 套，{rows.Count(r => r.CanSelect)} 套可定位清理。";
            if (requested is null) return;
            if (requested.Any(old => !rows.Any(row => row.CanSelect && row.Installation == old.Installation &&
                                                      row.CleanupTarget == old.CleanupTarget)))
            {
                InventoryStatus.Text = "目录、版本或运行状态已变化，请重新选择。";
                return;
            }
            foreach (var row in requested)
            {
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "explorer.exe"), $"/select,\"{row.CleanupTarget}\"") { UseShellExecute = false })?.Dispose();
            }
            InventoryStatus.Text = "已在资源管理器中定位。尚未卸载或删除文件。";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or ArgumentException or System.Text.Json.JsonException)
        {
            InventoryStatus.Text = $"检测或定位失败：{ex.Message}";
        }
        finally { InventoryPanel.IsEnabled = true; }
    }

    private async void Locate_Click(object sender, RoutedEventArgs e)
    {
        var selected = Versions.Items.OfType<InventoryItem>().Where(i => i.CanSelect && i.Selected).ToArray();
        if (selected.Length == 0)
        {
            InventoryStatus.Text = "尚未勾选可处理的旧版。";
            return;
        }
        var paths = string.Join("\n", selected.Select(i => $"{i.Installation.Version}：{i.CleanupTarget}"));
        if (MessageBox.Show(this, $"定位以下卸载程序或目录？\n\n{paths}\n\n请先备份工程。卸载可能改变文件关联；启动器不会自动卸载或删除。",
            "核对旧版路径", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            await ScanAsync(selected);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _operation?.Cancel();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _operation?.Cancel();
    }

    private async Task RunAsync(Func<IProgress<long>, CancellationToken, Task<string?>> action, string status, bool test = false)
    {
        if (_operation is not null)
        {
            return;
        }

        using var operation = new CancellationTokenSource();
        _operation = operation;
        DownloadButton.IsEnabled = VerifyButton.IsEnabled = TestButton.IsEnabled = false;
        LocateZipButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        ResultPath.Visibility = Visibility.Collapsed;
        TransferProgress.Value = 0;
        TransferProgress.IsIndeterminate = true;
        Status.Text = status;
        var progress = new Progress<long>(bytes =>
        {
            if (_operation != operation || operation.IsCancellationRequested)
            {
                return;
            }

            TransferProgress.IsIndeterminate = bytes == TransferProgress.Maximum;
            TransferProgress.Value = bytes;
            Status.Text = TransferProgress.IsIndeterminate ? "正在校验 SHA-256…" : $"正在下载：{bytes / 1048576d:F1} / 649 MiB";
        });

        try
        {
            _verifiedPath = await action(progress, operation.Token);
            if (test)
            {
                TransferProgress.Value = TransferProgress.Maximum;
                Status.Text = "测试下载完成，SHA-256 校验通过，临时文件已清除。";
            }
            else if (_verifiedPath is null)
            {
                Status.Text = "未找到校验通过的 ZIP，可下载或续传。";
            }
            else
            {
                TransferProgress.Value = TransferProgress.Maximum;
                Status.Text = "ZIP 已保存并通过 SHA-256 校验。";
            }
        }
        catch (OperationCanceledException)
        {
            Status.Text = operation.IsCancellationRequested
                ? (test ? "已取消测试，临时文件已清除。" : "操作已取消。未完成的下载可续传。")
                : "连接或读取超时。可重试续传或选择本地 ZIP。";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or System.Text.Json.JsonException)
        {
            Status.Text = $"操作失败：{exception.Message}";
        }
        finally
        {
            _operation = null;
            TransferProgress.IsIndeterminate = false;
            ResultPath.Text = _verifiedPath ?? "";
            ResultPath.Visibility = _verifiedPath is null ? Visibility.Collapsed : Visibility.Visible;
            UpdateAdvice();
            VerifyButton.IsEnabled = TestButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }
}
