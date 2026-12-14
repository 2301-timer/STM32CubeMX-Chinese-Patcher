using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using Microsoft.Win32;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher;

public partial class CubeMxPackageWindow : Window
{
    private readonly CubeMxUpdatePackageService _service = CubeMxUpdatePackageService.CreateDefault();
    private CancellationTokenSource? _operation;

    public CubeMxPackageWindow(string selectedPath, string version)
    {
        InitializeComponent();
        SelectedInstallation.Text = $"{version}  |  {selectedPath}";
        TransferProgress.Maximum = CubeMxUpdatePackage.Windows619.Size;
    }

    private async void Download_Click(object sender, RoutedEventArgs e) =>
        await RunAsync((progress, token) => _service.DownloadAsync(progress, token), verifyingLocal: false);

    private async void Verify_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "选择 ST 6.19.0 Windows 更新包", Filter = "ZIP 更新包 (*.zip)|*.zip" };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        await RunAsync(async (_, token) =>
        {
            await _service.VerifyLocalAsync(dialog.FileName, token);
            return dialog.FileName;
        }, verifyingLocal: true);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _operation?.Cancel();

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _operation?.Cancel();
    }

    private async Task RunAsync(Func<IProgress<long>, CancellationToken, Task<string>> action, bool verifyingLocal)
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
        Status.Text = verifyingLocal ? "正在校验本地 ZIP…" : "正在连接 ST 或检查缓存…";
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
            ResultPath.Text = await action(progress, operation.Token);
            ResultPath.Visibility = Visibility.Visible;
            TransferProgress.Value = TransferProgress.Maximum;
            Status.Text = "SHA-256 校验通过，安装目录未改动。";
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
            DownloadButton.IsEnabled = VerifyButton.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }
}
