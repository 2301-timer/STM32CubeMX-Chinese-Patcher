using System.IO;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher.ViewModels;

public sealed class CubeMxReleaseNotice : ObservableObject
{
    private readonly string _directory;
    private Version? _latest;
    private UpstreamCompatibility? _upstream;
    private Version? _installed;
    private bool _viewing;
    private bool _seen;
    private bool _failed;
    private bool _checking;

    public bool CanCheck => !_checking;

    internal CubeMxReleaseNotice(string? directory = null)
    {
        _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "STM32CubeMX-Chinese-Patcher", "release-notices");
    }

    private bool IsNewer => _installed is not null && _latest > _installed;
    private bool Verified => _latest is not null && _upstream?.Supports(_latest) == true;
    public bool Unread => IsNewer && Verified && !_seen;
    internal bool CanRecommendPackage => CanCheck && IsNewer && Verified &&
        _latest!.ToString() == CubeMxUpdatePackage.Windows619.TargetBuild.Split('-')[0];
    public string Summary
    {
        get
        {
            if (_checking) return "正在核对 ST 发行版与上游汉化兼容表…";
            if (_failed) return "暂时无法获取 ST 发行信息。";
            if (_latest is null) return "正在核对 ST 发行版与上游汉化兼容表…";
            var prefix = $"ST Windows 版 {_latest} · ";
            if (_upstream is null) return prefix + "无法确认上游汉化支持，暂不推荐更新。";
            prefix += $"上游汉化 {_upstream.Tag}";
            if (!Verified) return prefix + " 未列入该版本，暂不推荐更新。";
            return prefix + " 已验证该发行版。" +
                (_latest.ToString() == CubeMxUpdatePackage.Windows619.TargetBuild.Split('-')[0]
                    ? "" : "下方为固定版本包，不是该发行版；本地汉化需另行确认。");
        }
    }

    internal async Task CheckAsync(CancellationToken token, Func<CancellationToken, Task<Version>>? fetch = null,
        Func<CancellationToken, Task<UpstreamCompatibility>>? compatibility = null)
    {
        if (_checking || token.IsCancellationRequested) return;
        _checking = true;
        Refresh();
        try
        {
            var st = Task.Run(() => (fetch ?? StReleaseIndex.FetchAsync)(token), token);
            var upstream = Task.Run(() => (compatibility ?? UpstreamCompatibility.FetchAsync)(token), token);
            try { await Task.WhenAll(st, upstream); }
            catch (Exception ex) when (st.IsCompletedSuccessfully && !token.IsCancellationRequested)
            {
                AppLog.Write("WARN", $"上游汉化兼容表不可用：{ex.Message}");
            }
            if (token.IsCancellationRequested) return;
            var latest = await st;
            _upstream = upstream.IsCompletedSuccessfully ? await upstream : null;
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
        finally
        {
            _checking = false;
            Refresh();
        }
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
        if (_viewing && CanCheck && Unread && _latest is { } version)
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
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(Unread));
        OnPropertyChanged(nameof(CanRecommendPackage));
    }
}
