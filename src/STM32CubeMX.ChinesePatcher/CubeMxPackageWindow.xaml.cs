using System.ComponentModel;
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
    private bool _canDownload;
    private bool _recommended;
    private string? _verifiedPath;
    private CubeMxUpdateCheck? _check;
    internal string? RequestedPath { get; private set; }
    internal string? ExpectedVersion { get; private set; }

    internal CubeMxPackageWindow(MainViewModel viewModel)
    {
        InitializeComponent();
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

            (Advice.Text, _canDownload, _recommended) = check.Assess(package.TargetBuild);
            DownloadButton.Content = _recommended ? "下载 / 续传" : "仅下载 ZIP";
            DownloadButton.Visibility = _canDownload ? Visibility.Visible : Visibility.Collapsed;
            return await _service.FindVerifiedAsync(token);
        }, "正在核对版本和已有 ZIP…");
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
        if (!_canDownload || _verifiedPath is not null || (!_recommended &&
            MessageBox.Show(this, Advice.Text + "\n仍要单独下载 ZIP 吗？", "仅下载更新包",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes))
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

    private void Cancel_Click(object sender, RoutedEventArgs e) => _operation?.Cancel();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _operation?.Cancel();
    }

    private async Task RunAsync(Func<IProgress<long>, CancellationToken, Task<string?>> action, string status)
    {
        if (_operation is not null)
        {
            return;
        }

        using var operation = new CancellationTokenSource();
        _operation = operation;
        DownloadButton.IsEnabled = VerifyButton.IsEnabled = false;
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
            if (_verifiedPath is null)
            {
                Status.Text = "缓存和上次选择中没有可复用的更新包。";
            }
            else
            {
                TransferProgress.Value = TransferProgress.Maximum;
                Status.Text = "ZIP 已通过 SHA-256 校验，无需重复下载。";
            }
        }
        catch (OperationCanceledException)
        {
            Status.Text = operation.IsCancellationRequested
                ? "操作已取消。未完成的下载可续传。"
                : "连接或读取超时。可重试续传或选择本地 ZIP。";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Status.Text = $"操作失败：{exception.Message}";
        }
        finally
        {
            _operation = null;
            TransferProgress.IsIndeterminate = false;
            ResultPath.Text = _verifiedPath ?? "";
            ResultPath.Visibility = _verifiedPath is null ? Visibility.Collapsed : Visibility.Visible;
            DownloadButton.IsEnabled = _canDownload && _verifiedPath is null;
            VerifyButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }
}
