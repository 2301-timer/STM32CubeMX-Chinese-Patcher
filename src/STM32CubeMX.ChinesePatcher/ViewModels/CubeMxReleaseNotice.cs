using System.IO;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher.ViewModels;

public sealed class CubeMxReleaseNotice : ObservableObject
{
    private readonly string _directory;
    private Version? _latest;
    private UpstreamCompatibility? _upstream;
    private CubeMxBuild? _installed;
    private bool _viewing;
    private bool _seen;
    private bool _hasChecked;
    private bool _checking;

    public bool CanCheck => !_checking;

    internal CubeMxReleaseNotice(string? directory = null)
    {
        _directory = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "STM32CubeMX-Chinese-Patcher", "release-notices");
    }

    private string? TargetBuild => _latest is { } latest ? UpstreamCompatibility.TargetBuildFor(latest) : null;
    private bool IsNewer => _installed is { } installed && CubeMxBuild.TryParse(TargetBuild, out var target)
        && target.CompareTo(installed) > 0;
    private bool Verified => TargetBuild is { } target && _upstream?.Builds.Contains(target) == true;
    public bool Unread => IsNewer && Verified && !_seen;
    internal bool CanRecommendPackage => CanCheck && IsNewer && Verified &&
        TargetBuild == CubeMxUpdatePackage.Windows619.TargetBuild;

    public string OfficialStatus => _checking ? "检查中…"
        : _latest is { } latest ? latest.ToString()
        : _hasChecked ? "无法获取 ST 发行信息" : "尚未检查";

    public string CompatibilityStatus => _checking ? "检查中…"
        : _upstream is not { } upstream ? (_hasChecked ? "无法读取上游兼容表" : "尚未检查")
        : TargetBuild is not { } target ? $"{upstream.Tag} · 等待 ST 发行信息"
        : !Verified ? $"{upstream.Tag} · 未确认构建 {target}"
        : CubeMxCompatibility.SupportsCubeMxVersion(target) ? $"{upstream.Tag} · {target} 已验证，本地补丁支持"
        : $"{upstream.Tag} · {target} 已验证，本地补丁尚未验证";

    public string Summary
    {
        get
        {
            if (_checking || !_hasChecked) return "";
            if (_latest is null || !Verified) return "暂不推荐更新。";
            if (_installed is null) return "未能比较当前安装的构建号。";
            if (!IsNewer) return CubeMxBuild.TryParse(TargetBuild, out var target) && _installed.Value.CompareTo(target) == 0
                ? "当前已是最新版本。" : "当前构建比已核对的发布包更新。";
            return CanRecommendPackage ? "发现有汉化适配的新版。"
                : "发现上游已验证的新版；下方固定版本包不是该版本。";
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
            var st = ReadSourceAsync(fetch ?? StReleaseIndex.FetchAsync, "ST 版本索引", token);
            var upstream = ReadSourceAsync(compatibility ?? UpstreamCompatibility.FetchAsync, "上游汉化兼容表", token);
            await Task.WhenAll(st, upstream);
            if (token.IsCancellationRequested) return;
            _upstream = await upstream;
            _latest = await st;
            _hasChecked = true;
            _seen = _latest is { } latest && File.Exists(Marker(latest));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        finally
        {
            _checking = false;
            Refresh();
        }
    }

    private static async Task<T?> ReadSourceAsync<T>(Func<CancellationToken, Task<T>> fetch, string source,
        CancellationToken token) where T : class
    {
        try { return await fetch(token).ConfigureAwait(false); }
        catch (Exception ex) when (!token.IsCancellationRequested)
        {
            AppLog.Write("WARN", $"{source}不可用：{ex.Message}");
            return null;
        }
    }

    internal void SetInstalled(string? build)
    {
        _installed = CubeMxBuild.TryParse(build, out var parsed) ? parsed : null;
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
        OnPropertyChanged(nameof(OfficialStatus));
        OnPropertyChanged(nameof(CompatibilityStatus));
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(Unread));
        OnPropertyChanged(nameof(CanRecommendPackage));
    }
}
