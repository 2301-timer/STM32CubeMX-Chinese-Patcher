using System.IO;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher.ViewModels;

public sealed class CubeMxReleaseNotice : ObservableObject
{
    private readonly string _directory;
    private Version? _latest;
    private Version? _installed;
    private bool _viewing;
    private bool _seen;
    private bool _failed;

    internal CubeMxReleaseNotice(string? directory = null)
    {
        _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "STM32CubeMX-Chinese-Patcher", "release-notices");
    }

    private bool IsNewer => _installed is not null && _latest > _installed;
    public bool Unread => IsNewer && !_seen;
    public string Summary => _failed ? "暂时无法获取 ST 发行信息。" : _latest is null ? "正在检查 ST 官方版本…" :
        $"ST 官方 Windows 版：{_latest}" + (IsNewer ? "，高于当前选择。" : "。") +
        (_latest.ToString() == CubeMxUpdatePackage.Windows619.TargetBuild.Split('-')[0]
            ? "" : "下方下载包为固定版本，新版汉化兼容性需另行确认。");

    internal async Task CheckAsync(CancellationToken token, Func<CancellationToken, Task<Version>>? fetch = null)
    {
        try
        {
            var latest = await Task.Run(() => (fetch ?? StReleaseIndex.FetchAsync)(token), token);
            if (token.IsCancellationRequested) return;
            _latest = latest;
            _failed = false;
            _seen = File.Exists(Marker(latest));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            _failed = true;
            _latest = null;
            AppLog.Write("WARN", $"ST 版本检查失败：{ex.Message}");
        }
        Refresh();
    }

    internal void SetInstalled(string? build)
    {
        _installed = Version.TryParse(build?.TrimStart('>').Split('-')[0], out var v) && v.Build >= 0
            ? new Version(v.Major, v.Minor, v.Build) : null;
        Refresh();
    }

    internal void SetViewing(bool viewing)
    {
        _viewing = viewing;
        Refresh();
    }

    private string Marker(Version version) => Path.Combine(_directory, $"windows-{version}.seen");

    private void Refresh()
    {
        if (_viewing && Unread && _latest is { } version)
        {
            _seen = true;
            try
            {
                Directory.CreateDirectory(_directory);
                using var marker = File.Open(Marker(version), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Write("WARN", $"未能保存 ST 版本已读记录：{ex.Message}");
            }
        }
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(Unread));
    }
}
