using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Win32;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher;

public partial class CubeMxPackageWindow : Window
{
    private readonly CubeMxUpdatePackageService _service = CubeMxUpdatePackageService.CreateDefault();
    private CancellationTokenSource? _operation;
    private readonly CancellationTokenSource _closed = new();
    private bool _recommended;
    private string? _verifiedPath;
    private CubeMxUpdateCheck? _check;
    private readonly MainViewModel _viewModel;
    private string? _extraParent;
    internal string? RequestedPath { get; private set; }
    internal string? ExpectedVersion { get; private set; }

    internal CubeMxPackageWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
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
            SelectedStatus.Text = check.Selected?.Summary ?? "未检测到有效安装";
            SelectedInstallation.Text = check.Selected?.Installation.RootPath ?? viewModel.PathDisplay;
            if (check.Previous is { } previous)
            {
                PreviousStatus.Text = previous.Summary;
                PreviousPath.Text = previous.Installation.RootPath;
                PreviousInstallation.Visibility = Visibility.Visible;
            }
            if (check.Automatic is { } other)
            {
                AutomaticStatus.Text = other.Summary;
                AutomaticPath.Text = other.Installation.RootPath;
                OtherInstallation.Visibility = Visibility.Visible;
            }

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
        var (message, recommend) = _check.Assess(CubeMxUpdatePackage.Windows619.TargetBuild);
        _recommended = recommend && _viewModel.ReleaseNotice.CanRecommendPackage;
        Advice.Text = recommend && !_recommended ? "当前仅提供固定版本 ZIP 的手动下载。" : message;
    }

    private void SelectExisting_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择已有的 STM32CubeMX 目录", Multiselect = false };
        if (dialog.ShowDialog(this) == true)
        {
            RequestedPath = dialog.FolderName;
            DialogResult = true;
        }
    }

    private void Switch_Click(object sender, RoutedEventArgs e) => RequestSwitch(_check?.Automatic);

    private void Return_Click(object sender, RoutedEventArgs e) => RequestSwitch(_check?.Previous);

    private void RequestSwitch(CubeMxPairing? pairing)
    {
        if (pairing is null)
        {
            return;
        }

        RequestedPath = pairing.Installation.RootPath;
        ExpectedVersion = pairing.Installation.Version;
        DialogResult = true;
    }

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_verifiedPath is not null)
        {
            await RunAsync(async (_, token) =>
            {
                var path = await _service.FindVerifiedAsync(token);
                token.ThrowIfCancellationRequested();
                if (path is not null)
                {
                    Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "explorer.exe"), $"/select,\"{path}\"") { UseShellExecute = false })?.Dispose();
                }
                return path;
            }, "正在重新核对 ZIP…");
            return;
        }

        if (!_recommended && MessageBox.Show(this, Advice.Text + "\n确定下载并保留约 649 MiB 的 ZIP 吗？不会自动安装。",
            "下载更新包", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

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
            InventoryStatus.Text = $"已识别 {rows.Count} 套，{rows.Count(r => r.CanSelect)} 套早于当前和上次选择。";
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or ArgumentException)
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
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception)
        {
            Status.Text = $"操作失败：{exception.Message}";
        }
        finally
        {
            _operation = null;
            TransferProgress.IsIndeterminate = false;
            ResultPath.Text = _verifiedPath ?? "";
            ResultPath.Visibility = _verifiedPath is null ? Visibility.Collapsed : Visibility.Visible;
            DownloadButton.Content = _verifiedPath is null ? "下载并保留 ZIP" : "定位已下载 ZIP";
            DownloadButton.IsEnabled = true;
            VerifyButton.IsEnabled = TestButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }
}
