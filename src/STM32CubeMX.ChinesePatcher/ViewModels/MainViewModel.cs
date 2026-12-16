using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using STM32CubeMX.ChinesePatcher.Core.Abstractions;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Services;

namespace STM32CubeMX.ChinesePatcher.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly InstallationDetector _installationDetector;
    private readonly ProcessStateService _processStateService;
    private readonly PatchStateInspector _stateInspector;
    private readonly IOperationCoordinator _operationCoordinator;
    private readonly IPatcherSettingsStore _settingsStore;
    private readonly IClock _clock;
    private CubeMxInstallation? _installation;
    private readonly Action<ProcessStartInfo> _startProcess;
    private readonly InstallationPreference? _installationPreference;
    private int _operationActive;
    private bool _maintenanceSelection;
    private string? _maintenanceBaseline;
    private string? _managedFailure;
    private string _pathDisplay = "正在自动检测...";
    private string _detectionSourceText = "自动检测";
    private string _cubeVersion = "--";
    private string _versionDetail = "等待检测";
    private string _versionDetailToolTip = "等待检测";
    private string _versionAccent = "#6B7280";
    private string _versionSurface = "#F3F4F6";
    private string _runningValue = "--";
    private string _runningDetail = "等待检测";
    private string _runningAccent = "#6B7280";
    private string _runningSurface = "#F3F4F6";
    private string _runningIcon = "\uE783";
    private string _localizationValue = "--";
    private string _localizationDetail = "等待检测";
    private string _localizationAccent = "#6B7280";
    private string _localizationSurface = "#F3F4F6";
    private string _localizationIcon = "\uE783";
    private string _statusMessage = "正在读取本机 STM32CubeMX 状态";
    private string _statusAccent = "#1677A6";
    private string _statusSurface = "#EAF5FB";
    private string _statusBorder = "#A9D4E8";
    private CompatibilityLevel _compatibilityLevel = CompatibilityLevel.Blocked;
    private bool _isBusy;
    private bool _isProgressVisible;
    private bool _isWaitingForCubeMxExit;
    private int _progressValue;
    private string _progressText = string.Empty;
    private RunningState _runningState = RunningState.Unknown;
    private PatchInspection _inspection = new(
        LocalizationState.NotInstalled,
        "尚未检测。",
        false,
        false);
    private UpgradeRecoveryAssessment _upgradeRecovery = UpgradeRecoveryAssessment.None;

    public MainViewModel(
        InstallationDetector installationDetector,
        ProcessStateService processStateService,
        PatchStateInspector stateInspector,
        IOperationCoordinator operationCoordinator,
        IPatcherSettingsStore? settingsStore = null,
        IClock? clock = null,
        Action<ProcessStartInfo>? startProcess = null,
        InstallationPreference? installationPreference = null)
    {
        _installationDetector = installationDetector;
        _processStateService = processStateService;
        _stateInspector = stateInspector;
        _operationCoordinator = operationCoordinator;
        _settingsStore = settingsStore ?? NullPatcherSettingsStore.Instance;
        _clock = clock ?? new SystemClock();

        _startProcess = startProcess ?? StartProcess;
        _installationPreference = installationPreference;
        RefreshCommand = new AsyncRelayCommand(() => RunExclusiveAsync(() => RefreshDirectoryAsync(), shared: true), () => !IsBusy);
        LaunchCommand = new AsyncRelayCommand(LaunchAsync, CanLaunch);
        ApplyCommand = new AsyncRelayCommand(
            () => RunExclusiveAsync(() => PerformAsync(PatchOperation.Apply), shared: true),
            CanApply);
        RollbackCommand = new AsyncRelayCommand(
            () => RunExclusiveAsync(() => PerformAsync(PatchOperation.Rollback), shared: true),
            CanRollback);
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public CubeMxReleaseNotice ReleaseNotice { get; init; } = new();

    public AsyncRelayCommand LaunchCommand { get; }

    public AsyncRelayCommand ApplyCommand { get; }

    public AsyncRelayCommand RollbackCommand { get; }

    public ObservableCollection<LogEntryViewModel> Logs { get; } = [];

    public string AppVersion =>
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "1.1.0";

    public string PathDisplay
    {
        get => _pathDisplay;
        private set => SetProperty(ref _pathDisplay, value);
    }

    public string DetectionSourceText
    {
        get => _detectionSourceText;
        private set => SetProperty(ref _detectionSourceText, value);
    }

    public string CubeVersion
    {
        get => _cubeVersion;
        private set => SetProperty(ref _cubeVersion, value);
    }

    public string VersionDetail
    {
        get => _versionDetail;
        private set => SetProperty(ref _versionDetail, value);
    }

    public string VersionDetailToolTip
    {
        get => _versionDetailToolTip;
        private set => SetProperty(ref _versionDetailToolTip, value);
    }

    public string VersionAccent
    {
        get => _versionAccent;
        private set => SetProperty(ref _versionAccent, value);
    }

    public string VersionSurface
    {
        get => _versionSurface;
        private set => SetProperty(ref _versionSurface, value);
    }

    public string RunningValue
    {
        get => _runningValue;
        private set => SetProperty(ref _runningValue, value);
    }

    public string RunningDetail
    {
        get => _runningDetail;
        private set => SetProperty(ref _runningDetail, value);
    }

    public string RunningAccent
    {
        get => _runningAccent;
        private set => SetProperty(ref _runningAccent, value);
    }

    public string RunningSurface
    {
        get => _runningSurface;
        private set => SetProperty(ref _runningSurface, value);
    }

    public string RunningIcon
    {
        get => _runningIcon;
        private set => SetProperty(ref _runningIcon, value);
    }

    public string LocalizationValue
    {
        get => _localizationValue;
        private set => SetProperty(ref _localizationValue, value);
    }

    public string LocalizationDetail
    {
        get => _localizationDetail;
        private set => SetProperty(ref _localizationDetail, value);
    }

    public string LocalizationAccent
    {
        get => _localizationAccent;
        private set => SetProperty(ref _localizationAccent, value);
    }

    public string LocalizationSurface
    {
        get => _localizationSurface;
        private set => SetProperty(ref _localizationSurface, value);
    }

    public string LocalizationIcon
    {
        get => _localizationIcon;
        private set => SetProperty(ref _localizationIcon, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string StatusAccent
    {
        get => _statusAccent;
        private set => SetProperty(ref _statusAccent, value);
    }

    public string StatusSurface
    {
        get => _statusSurface;
        private set => SetProperty(ref _statusSurface, value);
    }

    public string StatusBorder
    {
        get => _statusBorder;
        private set => SetProperty(ref _statusBorder, value);
    }

    public CompatibilityLevel CompatibilityLevel
    {
        get => _compatibilityLevel;
        private set => SetProperty(ref _compatibilityLevel, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanBrowse));
                RaiseCommandStates();
            }
        }
    }

    public bool CanBrowse => !IsBusy;

    public bool NeedsRunningStateRefresh =>
        !IsBusy
        && _installation is not null
        && _isWaitingForCubeMxExit;

    public bool IsProgressVisible
    {
        get => _isProgressVisible;
        private set => SetProperty(ref _isProgressVisible, value);
    }

    public int ProgressValue
    {
        get => _progressValue;
        private set => SetProperty(ref _progressValue, value);
    }

    public string ProgressText
    {
        get => _progressText;
        private set => SetProperty(ref _progressText, value);
    }

    public bool IsUpgradeRecoveryAvailable => _upgradeRecovery.IsRecoveryAvailable;

    public UpgradeRecoveryAssessment UpgradeRecovery => _upgradeRecovery;

    public string ApplyButtonText =>
        _inspection.State == LocalizationState.Installed
            ? "重新汉化"
            : _upgradeRecovery.IsRecoveryAvailable
                ? "一键恢复"
                : _inspection.State == LocalizationState.NeedsUpdate ? "更新汉化" : "一键汉化";

    private async Task RunExclusiveAsync(Func<Task> action, bool shared = false)
    {
        if (Interlocked.CompareExchange(ref _operationActive, 1, 0) != 0) return;
        try
        {
            IsBusy = true;
            FileStream? lease;
            try
            {
                lease = shared ? _installationPreference?.AcquireOperation() : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StatusMessage = "其他窗口正在操作或无法获取操作锁，请稍后重试。";
                (StatusAccent, StatusSurface, StatusBorder) = ("#A96000", "#FFF7E6", "#F2CA85");
                AddLog("WARN", $"{StatusMessage} {ex.Message}");
                return;
            }
            using (lease) await action();
        }
        finally
        {
            IsBusy = false;
            Interlocked.Exchange(ref _operationActive, 0);
            IsProgressVisible = false;
        }
    }

    public Task InitializeAsync() => RunExclusiveAsync(() => RefreshDirectoryAsync(initial: true), shared: true);

    public Task SelectManualPathAsync(string path) => RunExclusiveAsync(async () =>
    {
        try
        {
            if (_installationPreference?.ReadQueue() is not null)
                await OpenMaintenanceCoreAsync(path);
            else
                await RefreshStatusAsync(path, rememberSelection: true);
        }
        catch (Exception ex) when (IsQueueError(ex)) { ShowSwitchError(ex.Message); }
    }, shared: true);

    internal Task OpenMaintenanceAsync(string path) => RunExclusiveAsync(() => OpenMaintenanceCoreAsync(path), shared: true);

    private async Task OpenMaintenanceCoreAsync(string path)
    {
        if (!_maintenanceSelection) _maintenanceBaseline = _installation?.RootPath;
        _maintenanceSelection = true;
        await RefreshStatusAsync(path);
        if (_installation is not null) AddLog("INFO", "正在维护候选目录，当前版本与保护版本记录不变。");
    }

    internal Task<VersionProbe> ProbeVersionAsync(string path) => Task.Run(() => ProbeVersion(path));

    private VersionProbe ProbeVersion(string path) => VersionProbe.Read(path, _installationDetector, _stateInspector, _processStateService);

    internal Task PromoteVersionAsync(string path, string expectedVersion) => RunExclusiveAsync(async () =>
    {
        try
        {
            var preference = _installationPreference;
            if (preference is null) { ShowSwitchError("未配置版本队列存储。"); return; }
            var queue = preference.ReadQueue();
            var current = queue?.Current ?? (_maintenanceSelection ? _maintenanceBaseline : _installation?.RootPath) ?? preference.Read();
            if (current is null && _maintenanceSelection)
                current = (await Task.Run(_installationDetector.Detect)).Installation?.RootPath;
            var normalized = await ProbeVersionAsync(path);
            if (!normalized.CanUse || normalized.Installation is not { } target ||
                !string.Equals(target.Version, expectedVersion, StringComparison.OrdinalIgnoreCase))
            {
                ShowSwitchError(normalized.Failure ?? "目标构建、汉化或运行状态未通过复检；版本队列不变。");
                return;
            }

            var original = current is not null ? await ProbeVersionAsync(current) : null;
            if (original?.Running == RunningState.Running || original is { Running: RunningState.Unknown, Failure: null })
            {
                ShowSwitchError("当前版本正在运行或运行状态不明，请确认关闭后再启用候选版本。");
                return;
            }
            var currentUsable = original?.CanUse == true;
            var protectionUsable = queue?.Protected is { } protection && (await ProbeVersionAsync(protection)).CanUse;
            var next = queue is not null ? queue.Promote(target.RootPath, currentUsable, protectionUsable)
                : VersionQueue.Change(target.RootPath, currentUsable ? current : null, [current, preference.ReadPrevious()]);
            preference.SaveQueue(next);
            _maintenanceSelection = false;
            await RefreshStatusAsync(target.RootPath);
            AddLog("OK", $"已启用 STM32CubeMX {target.Version}，版本队列已保存。");
        }
        catch (Exception ex) when (IsQueueError(ex)) { ShowSwitchError(ex.Message); }
    }, shared: true);

    internal Task SetProtectedVersionAsync(string path, string expectedVersion) => RunExclusiveAsync(async () =>
    {
        try
        {
            var preference = _installationPreference;
            var queue = preference?.ReadQueue();
            var current = queue?.Current ?? (_maintenanceSelection ? _maintenanceBaseline : _installation?.RootPath) ?? preference?.Read();
            if (preference is null || current is null || VersionQueue.Same(current, path))
            {
                ShowSwitchError("请选用与当前版本不同的安装目录作为保护版本。");
                return;
            }

            var candidate = await ProbeVersionAsync(path);
            if (!candidate.CanUse || candidate.Installation is not { } target ||
                !string.Equals(target.Version, expectedVersion, StringComparison.OrdinalIgnoreCase))
            {
                ShowSwitchError(candidate.Failure ?? "候选未通过复检，保护版本不变。");
                return;
            }

            var fallbackPool = preference.ReadPrevious() is { } previous ? new[] { previous } : [];
            preference.SaveQueue(VersionQueue.Change(current, target.RootPath, [queue?.Protected, .. queue?.Pool ?? fallbackPool]));
            ReportVersionChange($"已将 {target.Version} 设为保护版本；当前版本不变。");
        }
        catch (Exception ex) when (IsQueueError(ex)) { ShowSwitchError(ex.Message); }
    }, shared: true);

    internal Task UseProtectedVersionAsync(string expectedPath, string expectedVersion) => RunExclusiveAsync(async () =>
    {
        try
        {
            var preference = _installationPreference;
            var queue = preference?.ReadQueue();
            if (queue?.Protected is not { } path || !VersionQueue.Same(path, expectedPath))
            {
                ShowSwitchError("保护版本已变化，请重新检查。");
                return;
            }

            var current = await ProbeVersionAsync(queue.Current);
            if (current.Running == RunningState.Running || current is { Running: RunningState.Unknown, Failure: null })
            {
                ShowSwitchError("当前版本正在运行或运行状态不明，请确认关闭后再切换。");
                return;
            }
            var protection = await ProbeVersionAsync(path);
            if (!protection.CanUse || protection.Installation is not { } next ||
                !string.Equals(next.Version, expectedVersion, StringComparison.OrdinalIgnoreCase))
            {
                ShowSwitchError("保护版本未通过复检或构建已变化，版本队列不变。");
                return;
            }
            if (current.Failure is { } reason)
            {
                await RecoverVersionAsync(queue, path, reason);
                return;
            }

            preference!.SaveQueue(queue.Promote(next.RootPath, current.CanUse, protectionUsable: false));
            _maintenanceSelection = false;
            await RefreshStatusAsync(next.RootPath);
            ReportVersionChange(current.CanUse
                ? $"已切换到 {next.Version}，原当前版本已进入保护位。"
                : $"已切换到 {next.Version}，原当前版本未通过保护复检，已移入版本池。");
        }
        catch (Exception ex) when (IsQueueError(ex)) { ShowSwitchError(ex.Message); }
    }, shared: true);

    private void ReportVersionChange(string message)
    {
        StatusMessage = message;
        (StatusAccent, StatusSurface, StatusBorder) = ("#1C7C54", "#ECF8F1", "#A7DFC1");
        AddLog("OK", message);
    }

    private async Task<bool> TryRecoverVersionAsync(VersionQueue queue, string reason)
    {
        if (queue.Protected is not { } path || !((await ProbeVersionAsync(path)).CanUse)) return false;
        await RecoverVersionAsync(queue, path, reason);
        return true;
    }

    private async Task RecoverVersionAsync(VersionQueue queue, string path, string reason)
    {
        _installationPreference!.SaveQueue(queue.Recover());
        _maintenanceSelection = false;
        await RefreshStatusAsync(path);
        StatusMessage = $"已切回保护版本 {_installation?.Version}，未启动 CubeMX。原因：{reason}";
        AddLog("WARN", StatusMessage);
    }

    private static bool IsQueueError(Exception exception) =>
        exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException;

    internal Task SwitchVersionAsync(string path, string? expectedVersion = null) =>
        RunExclusiveAsync(() => RefreshStatusAsync(path, rememberSelection: true, checkedSwitch: true,
            expectedVersion: expectedVersion), shared: true);

    internal Task<CubeMxUpdateCheck> CheckVersionsAsync()
    {
        var displayed = _maintenanceSelection ? _maintenanceBaseline : _installation?.RootPath;
        var candidate = _maintenanceSelection ? _installation?.RootPath : null;
        return Task.Run(() =>
        {
            var queue = _installationPreference?.ReadQueue();
            var current = queue?.Current ?? displayed ?? _installationPreference?.Read()
                ?? _installationDetector.Detect().Installation?.RootPath;
            var protection = queue?.Protected;
            var pool = queue?.Pool ?? (_installationPreference?.ReadPrevious() is { } previous ? [previous] : []);
            var currentProbe = current is null ? null : ProbeVersion(current);
            var check = CubeMxUpdateCheck.Inspect(_installationDetector, _stateInspector, current, protection);
            return check with {
                CurrentPath = current, ProtectedPath = protection,
                CurrentFailure = current is null ? "未检测到当前安装。" : currentProbe?.Failure,
                CurrentRunning = currentProbe?.Running ?? RunningState.Unknown,
                ProtectionUsable = protection is not null && ProbeVersion(protection).CanUse,
                PoolPaths = candidate is null ? pool : [.. pool, candidate]
            };
        });
    }

    public Task RefreshSelectedStatusAsync() => _installationPreference is null || _maintenanceSelection || _installation is null
        ? RefreshRunningStateAsync(refreshLocalization: true)
        : RunExclusiveAsync(async () =>
        {
            try
            {
                var queue = _installationPreference.ReadQueue();
                if (queue is null) await RefreshRunningCoreAsync(refreshLocalization: true);
                else await RefreshQueueAsync(queue);
            }
            catch (Exception ex) when (IsQueueError(ex)) { ShowSwitchError(ex.Message); }
        }, shared: true);

    internal async Task<IReadOnlyList<InventoryItem>> ScanVersionsAsync(string? extraParent)
    {
        var check = await CheckVersionsAsync();
        return await Task.Run(() => CubeMxInventory.Scan(_installationDetector, _processStateService, check,
            check.CurrentPath, check.ProtectedPath, extraParent)
            .Where(row => !VersionQueue.Same(row.PathText, check.CurrentPath) && !VersionQueue.Same(row.PathText, check.ProtectedPath)).ToArray());
    }

    public Task RefreshRunningStateAsync(bool refreshLocalization = false) => _installation is null
        ? Task.CompletedTask : RunExclusiveAsync(() => RefreshRunningCoreAsync(refreshLocalization));

    private async Task RefreshRunningCoreAsync(bool refreshLocalization)
    {
        var installation = _installation;
        if (installation is null)
        {
            return;
        }

        var previousState = _runningState;
        try
        {
            var (runningState, inspection) = await Task.Run(() =>
            {
                var running = _processStateService.GetState(installation);
                var checkLocalization = refreshLocalization
                    || (previousState != RunningState.Stopped && running == RunningState.Stopped);
                return (running, checkLocalization ? _stateInspector.Inspect(installation) : null);
            });

            _runningState = runningState;
            _isWaitingForCubeMxExit = runningState switch
            {
                RunningState.Running => true,
                RunningState.Stopped => false,
                _ => _isWaitingForCubeMxExit
            };
            if (runningState != previousState || (inspection is not null && inspection != _inspection))
            {
                _inspection = inspection ?? _inspection;
                _upgradeRecovery = PatchUpgradeRecovery.Evaluate(installation, _inspection, LoadSettingsSafely().LastApplied);
                UpdateDisplay();
                if (previousState == RunningState.Running && runningState == RunningState.Stopped)
                {
                    AddLog("INFO", "已检测到 STM32CubeMX 关闭，可以继续操作。");
                }
            }
        }
        catch (Exception exception)
        {
            AppLog.Write("ERROR", exception.Message);
            _runningState = RunningState.Unknown;
            UpdateDisplay();
            AddLog("ERROR", $"刷新运行状态失败：{exception.Message}");
        }
    }

    public Task LaunchAsync() => CanLaunch() ? RunExclusiveAsync(LaunchCoreAsync, shared: true) : Task.CompletedTask;

    private async Task LaunchCoreAsync()
    {
        var installation = _installation!;
        var launchRequested = false;
        StatusMessage = "正在检查汉化启动条件";
        StatusAccent = "#1677A6";

        try
        {
            var detection = await Task.Run(() => _installationDetector.DetectManualPath(installation.RootPath));
            if (detection.Installation is not { } detected)
            {
                if (!_maintenanceSelection && _installationPreference?.ReadQueue() is { } queue
                    && VersionQueue.Same(queue.Current, installation.RootPath)
                    && (await ProbeVersionAsync(queue.Current)).Failure is { } failure
                    && await TryRecoverVersionAsync(queue, failure)) return;
                SetNotDetected("所选安装目录已不可用，请重新检测后再启动。");
                AddLog("WARN", StatusMessage);
                return;
            }

            var current = detected with { Source = installation.Source };
            var status = await Task.Run(() => (
                Inspection: _stateInspector.Inspect(current),
                Running: _processStateService.GetState(current)));
            _installation = current;
            _upgradeRecovery = PatchUpgradeRecovery.Evaluate(current, status.Inspection, LoadSettingsSafely().LastApplied);
            _inspection = status.Inspection;
            _runningState = status.Running;
            _isWaitingForCubeMxExit = _runningState == RunningState.Running;
            UpdateDisplay();
            if (!_maintenanceSelection && _installationPreference?.ReadQueue() is { } activeQueue
                && VersionQueue.Same(activeQueue.Current, current.RootPath) && _runningState != RunningState.Running
                && (await ProbeVersionAsync(current.RootPath)).Failure is { } unavailable)
            {
                if (await TryRecoverVersionAsync(activeQueue, unavailable)) return;
                ShowSwitchError(unavailable);
                return;
            }
            if (!IsLaunchReady())
            {
                AddLog("WARN", $"已取消启动：{StatusMessage}");
                return;
            }

            StatusMessage = "正在启动 STM32CubeMX…";
            StatusAccent = "#1677A6";
            _startProcess(new ProcessStartInfo(current.ExecutablePath)
            {
                WorkingDirectory = current.RootPath,
                UseShellExecute = false
            });
            launchRequested = true;
            AddLog("INFO", "已调用 STM32CubeMX 原启动程序，未修改启动配置。");

            _runningState = await Task.Run(() => _processStateService.GetState(current));
            if (_runningState == RunningState.Stopped)
            {
                // Allow time for the native launcher to hand off to the bundled JRE.
                await Task.Delay(TimeSpan.FromSeconds(2));
                _runningState = await Task.Run(() => _processStateService.GetState(current));
            }

            _isWaitingForCubeMxExit = _runningState != RunningState.Stopped;
            UpdateDisplay();
            if (_runningState == RunningState.Stopped)
            {
                StatusMessage = "未检测到 CubeMX 已启动，也可直接运行安装目录中的 STM32CubeMX.exe。";
                StatusAccent = "#A96000";
                AddLog("WARN", StatusMessage);
            }
        }
        catch (Exception exception)
        {
            AppLog.Write("ERROR", exception.Message);
            if (!launchRequested && !_maintenanceSelection && exception is System.ComponentModel.Win32Exception { NativeErrorCode: 2 or 3 or 193 })
            {
                try
                {
                    if (_installationPreference?.ReadQueue() is { } queue && VersionQueue.Same(queue.Current, installation.RootPath)
                        && await TryRecoverVersionAsync(queue, "系统确认当前启动程序不可用")) return;
                }
                catch (Exception ex) when (IsQueueError(ex)) { AddLog("WARN", ex.Message); }
            }
            _runningState = RunningState.Unknown;
            _isWaitingForCubeMxExit = launchRequested;
            UpdateDisplay();
            StatusMessage = launchRequested
                ? "已调用 CubeMX 原启动程序，但无法确认是否已启动。"
                : $"启动失败：{exception.Message}。也可使用 CubeMX 原有启动方式。";
            StatusAccent = "#B42318";
            AddLog("ERROR", $"{StatusMessage}（{exception.Message}）");
        }
    }

    private static void StartProcess(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("系统未返回 CubeMX 进程");
    }

    private async Task RefreshDirectoryAsync(bool initial = false)
    {
        try
        {
            if (_installationPreference?.ReadQueue() is { } queue)
                await RefreshQueueAsync(queue);
            else if (initial)
                await RefreshStatusAsync(_installationPreference?.Read(), fallBackToAutomatic: true);
            else if (_maintenanceSelection)
            {
                _maintenanceSelection = false;
                await RefreshStatusAsync(_installationPreference?.Read(), fallBackToAutomatic: true);
            }
            else
                await RefreshStatusAsync(_installation?.RootPath, _installation?.Source ?? DetectionSource.Manual);
        }
        catch (Exception ex) when (IsQueueError(ex)) { SetNotDetected($"无法读取或保存版本队列：{ex.Message}"); }
    }

    private async Task RefreshQueueAsync(VersionQueue queue)
    {
        var state = await ProbeVersionAsync(queue.Current);
        if (state.Failure is { } reason && state.Running != RunningState.Running
            && await TryRecoverVersionAsync(queue, reason)) return;

        _maintenanceSelection = false;
        await RefreshStatusAsync(queue.Current);
        if (state.Failure is not { } failure) return;
        _managedFailure = failure;
        StatusMessage = $"当前版本不可用：{failure}。未找到可切回的保护版本。";
        (StatusAccent, StatusSurface, StatusBorder) = ("#B42318", "#FFF1F0", "#F5B8B3");
    }

    private async Task RefreshStatusAsync(
        string? rootPath = null,
        DetectionSource source = DetectionSource.Manual,
        bool rememberSelection = false,
        bool fallBackToAutomatic = false,
        bool checkedSwitch = false,
        string? expectedVersion = null)
    {
        StatusMessage = rootPath is null ? "正在自动检测安装信息" : "正在验证所选目录";
        StatusAccent = "#1677A6";

        try
        {
            var result = await Task.Run(() =>
            {
                if (rootPath is null)
                {
                    return _installationDetector.Detect();
                }

                var selected = _installationDetector.DetectManualPath(rootPath);
                if (selected.Installation is { } found)
                {
                    return selected with { Installation = found with { Source = source } };
                }

                return fallBackToAutomatic ? _installationDetector.Detect() : selected;
            });
            if (!result.Found)
            {
                if (checkedSwitch)
                {
                    ShowSwitchError(result.Warnings.LastOrDefault() ?? "目标目录不可用。");
                    return;
                }

                SetNotDetected(result.Warnings.LastOrDefault() ?? "未检测到 STM32CubeMX 安装目录。");
                AddLog("WARN", "未检测到有效安装目录，可点击浏览手动选择。");
                return;
            }

            var installation = result.Installation!;
            var status = await Task.Run(() => (
                Running: _processStateService.GetState(installation),
                Inspection: _stateInspector.Inspect(installation),
                Settings: LoadSettingsSafely()));

            if (checkedSwitch)
            {
                if (expectedVersion is not null && !string.Equals(expectedVersion, installation.Version, StringComparison.OrdinalIgnoreCase))
                {
                    ShowSwitchError("目标版本已变化，请重新检查。");
                    return;
                }

                if (CubeMxCompatibility.Evaluate(installation).Level != CompatibilityLevel.Verified ||
                    !File.Exists(Path.Combine(installation.RootPath, "jre", "bin", "javaw.exe")) ||
                    !File.Exists(Path.Combine(installation.RootPath, "db", "mcu", "families.xml")))
                {
                    ShowSwitchError("目标版本或 JRE 未适配，或缺少 Java 程序、芯片数据库。请用浏览查看详情。");
                    return;
                }

                if (status.Inspection.State is LocalizationState.Damaged or LocalizationState.Conflict)
                {
                    ShowSwitchError(status.Inspection.Message);
                    return;
                }
            }

            if (rememberSelection && _installationPreference?.Save(installation.RootPath, _installation?.RootPath) == false)
            {
                ShowSwitchError("无法保存所选目录，请检查本机配置文件权限。");
                return;
            }

            _managedFailure = null;
            _installation = installation;
            _runningState = status.Running;
            _isWaitingForCubeMxExit = status.Running == RunningState.Running;
            _inspection = status.Inspection;
            _upgradeRecovery = PatchUpgradeRecovery.Evaluate(
                installation,
                status.Inspection,
                status.Settings.LastApplied);
            UpdateDisplay();
            AddLog("INFO", $"已检测到 STM32CubeMX {installation.Version}（JRE {installation.JavaVersion}）。");
            if (_upgradeRecovery.IsRecoveryAvailable)
            {
                AddLog("WARN", _upgradeRecovery.Message);
            }

            if (CompatibilityLevel == CompatibilityLevel.UnverifiedAllowed)
            {
                AddLog(
                    "WARN",
                    $"当前版本 {installation.Version} 不在已验证列表（{CubeMxCompatibility.SupportedVersionRange}）内：{CubeMxCompatibility.UnverifiedAllowedMessage}");
            }
        }
        catch (Exception exception)
        {
            AppLog.Write("ERROR", exception.Message);
            if (checkedSwitch)
            {
                ShowSwitchError(exception.Message);
                return;
            }
            SetNotDetected($"检测失败：{exception.Message}");
            AddLog("ERROR", $"检测失败：{exception.Message}");
        }
    }

    private void ShowSwitchError(string reason)
    {
        StatusMessage = $"未切换目录：{reason}";
        (StatusAccent, StatusSurface, StatusBorder) = ("#B42318", "#FFF1F0", "#F5B8B3");
        AddLog("WARN", StatusMessage);
    }

    private async Task PerformAsync(PatchOperation operation)
    {
        var installation = _installation;
        if (installation is null)
        {
            StatusMessage = "请先选择有效的 STM32CubeMX 安装目录";
            StatusAccent = "#B42318";
            StatusSurface = "#FFF1F0";
            StatusBorder = "#F5B8B3";
            return;
        }

        IsProgressVisible = true;
        ProgressValue = 0;
        ProgressText = operation == PatchOperation.Apply
            ? (_upgradeRecovery.IsRecoveryAvailable ? "准备恢复汉化" : "准备汉化")
            : "准备回退";
        var acceptingProgress = true;
        var progress = new Progress<OperationProgress>(value =>
        {
            if (!acceptingProgress) return;
            ProgressValue = value.Percentage;
            ProgressText = value.Message;
        });

        try
        {
            var result = await _operationCoordinator.ExecuteAsync(
                operation,
                installation,
                progress);
            if (result.Succeeded)
            {
                await Task.Run(() => PersistOperationOutcome(operation, installation));
            }

            StatusMessage = result.Message;
            (StatusAccent, StatusSurface, StatusBorder) = result.Succeeded
                ? ("#1C7C54", "#ECF8F1", "#A7DFC1")
                : ("#B42318", "#FFF1F0", "#F5B8B3");
            AddLog(result.Succeeded ? "OK" : "ERROR", result.Message);
            foreach (var detail in result.Details)
            {
                AddLog("INFO", detail);
            }
        }
        catch (Exception exception)
        {
            AppLog.Write("ERROR", exception.Message);
            StatusMessage = exception.Message;
            StatusAccent = "#B42318";
            StatusSurface = "#FFF1F0";
            StatusBorder = "#F5B8B3";
            AddLog("ERROR", exception.Message);
        }
        finally
        {
            acceptingProgress = false;
            ProgressValue = 100;
            await RefreshStatusAsync(installation.RootPath, installation.Source);
        }
    }

    private void UpdateDisplay()
    {
        var installation = _installation!;
        var versionAssessment = CubeMxCompatibility.Evaluate(installation);
        var assessment = CubeMxCompatibility.Evaluate(installation, _runningState, _inspection);
        CompatibilityLevel = assessment.Level;

        PathDisplay = installation.RootPath;
        DetectionSourceText = _maintenanceSelection ? "候选维护 · 未切换" : SourceToText(installation.Source);
        CubeVersion = installation.Version;
        if (!_maintenanceSelection) ReleaseNotice.SetInstalled(installation.Version);
        (VersionDetail, VersionAccent, VersionSurface, VersionDetailToolTip) = versionAssessment.Level switch
        {
            CompatibilityLevel.Verified => (
                $"JRE {installation.JavaVersion} · 已验证兼容",
                "#1C7C54",
                "#ECF8F1",
                $"已验证完整版本：{CubeMxCompatibility.SupportedVersionRange}（最新验证：{CubeMxCompatibility.LatestValidatedVersion}）"),
            CompatibilityLevel.UnverifiedAllowed => (
                $"JRE {installation.JavaVersion} · 未验证可启用",
                "#A96000",
                "#FFF7E6",
                $"当前版本 {installation.Version} 不在已验证列表（{CubeMxCompatibility.SupportedVersionRange}）内，{CubeMxCompatibility.UnverifiedAllowedMessage}"),
            _ => (
                $"JRE {installation.JavaVersion} · 不兼容（需 JRE 21+）",
                "#B42318",
                "#FFF1F0",
                versionAssessment.Message)
        };

        (RunningValue, RunningDetail, RunningAccent, RunningSurface) = _runningState switch
        {
            RunningState.Running => ("运行中", "请关闭 CubeMX 后再修改", "#B42318", "#FFF1F0"),
            RunningState.Stopped => ("未运行", "配置文件可安全修改", "#1C7C54", "#ECF8F1"),
            _ => ("未知", "无法读取完整进程信息", "#A96000", "#FFF7E6")
        };
        RunningIcon = _runningState switch
        {
            RunningState.Stopped => "\uE73E",
            RunningState.Running => "\uE769",
            _ => "\uE783"
        };

        if (_upgradeRecovery.IsRecoveryAvailable)
        {
            LocalizationValue = "补丁已丢失";
            LocalizationAccent = "#A96000";
            LocalizationSurface = "#FFF7E6";
            LocalizationDetail = versionAssessment.IsJavaSupported
                ? $"已从 {_upgradeRecovery.PreviousVersion} 升级到 {_upgradeRecovery.CurrentVersion}，原有汉化补丁已被清除，可一键恢复。"
                : $"已从 {_upgradeRecovery.PreviousVersion} 升级到 {_upgradeRecovery.CurrentVersion}，原有汉化补丁已被清除，需内置 JRE 21+ 方可恢复。";
            LocalizationIcon = "\uE895";
        }
        else
        {
            (LocalizationValue, LocalizationAccent, LocalizationSurface) = _inspection.State switch
            {
                LocalizationState.Installed => ("已汉化", "#1C7C54", "#ECF8F1"),
                LocalizationState.NotInstalled => ("未汉化", "#52606D", "#F2F5F7"),
                LocalizationState.NeedsUpdate => ("需要更新", "#A96000", "#FFF7E6"),
                LocalizationState.Damaged => ("配置异常", "#B42318", "#FFF1F0"),
                LocalizationState.Conflict => ("配置冲突", "#B42318", "#FFF1F0"),
                _ => ("未知", "#52606D", "#F2F5F7")
            };
            LocalizationDetail = _inspection.Message;
            LocalizationIcon = _inspection.State switch
            {
                LocalizationState.Installed => "\uE73E",
                LocalizationState.NotInstalled => "\uE711",
                LocalizationState.NeedsUpdate => "\uE895",
                _ => "\uE783"
            };
        }

        StatusMessage = assessment.Level == CompatibilityLevel.Verified && !_upgradeRecovery.IsRecoveryAvailable
            && _inspection.State == LocalizationState.NeedsUpdate
            ? "请先更新所选目录的汉化补丁，再启动汉化版。"
            : CubeMxCompatibility.FormatStatusMessage(assessment, _inspection, _upgradeRecovery);
        (StatusAccent, StatusSurface, StatusBorder) = assessment.Level switch
        {
            CompatibilityLevel.Blocked when _runningState == RunningState.Unknown =>
                ("#A96000", "#FFF7E6", "#F2CA85"),
            CompatibilityLevel.Blocked =>
                ("#B42318", "#FFF1F0", "#F5B8B3"),
            CompatibilityLevel.UnverifiedAllowed =>
                ("#A96000", "#FFF7E6", "#F2CA85"),
            _ when _upgradeRecovery.IsRecoveryAvailable =>
                ("#A96000", "#FFF7E6", "#F2CA85"),
            _ => _inspection.State switch
            {
                LocalizationState.NeedsUpdate => ("#A96000", "#FFF7E6", "#F2CA85"),
                LocalizationState.Damaged => ("#B42318", "#FFF1F0", "#F5B8B3"),
                _ => ("#1C7C54", "#ECF8F1", "#A7DFC1")
            }
        };

        OnPropertyChanged(nameof(IsUpgradeRecoveryAvailable));
        OnPropertyChanged(nameof(UpgradeRecovery));
        OnPropertyChanged(nameof(ApplyButtonText));
        RaiseCommandStates();
    }

    private void SetNotDetected(string reason)
    {
        if (!_maintenanceSelection) ReleaseNotice.SetInstalled(null);
        _installation = null;
        _runningState = RunningState.Unknown;
        _isWaitingForCubeMxExit = false;
        _inspection = new PatchInspection(LocalizationState.NotInstalled, "尚未检测。", false, false);
        _upgradeRecovery = UpgradeRecoveryAssessment.None;
        CompatibilityLevel = CompatibilityLevel.Blocked;
        PathDisplay = "未检测到安装目录";
        DetectionSourceText = "请手动选择";
        CubeVersion = "未检测到";
        VersionDetail = "--";
        VersionDetailToolTip = "等待有效安装目录";
        VersionAccent = "#6B7280";
        VersionSurface = "#F3F4F6";
        RunningValue = "未知";
        RunningDetail = "等待有效安装目录";
        RunningAccent = "#6B7280";
        RunningSurface = "#F3F4F6";
        RunningIcon = "\uE783";
        LocalizationValue = "未知";
        LocalizationDetail = "等待有效安装目录";
        LocalizationAccent = "#6B7280";
        LocalizationSurface = "#F3F4F6";
        LocalizationIcon = "\uE783";
        StatusMessage = reason;
        StatusAccent = "#A96000";
        StatusSurface = "#FFF7E6";
        StatusBorder = "#F2CA85";
        OnPropertyChanged(nameof(IsUpgradeRecoveryAvailable));
        OnPropertyChanged(nameof(UpgradeRecovery));
        OnPropertyChanged(nameof(ApplyButtonText));
        RaiseCommandStates();
    }

    private bool CanApply() =>
        !IsBusy
        && _installation is not null
        && CubeMxCompatibility.Evaluate(_installation, _runningState, _inspection).CanApply;

    private bool CanRollback() =>
        !IsBusy
        && _installation is not null
        && _runningState == RunningState.Stopped
        && _inspection.HasManagedIniLine;

    private bool CanLaunch() => !IsBusy && IsLaunchReady();

    private bool IsLaunchReady() =>
        _installation is not null
        && _managedFailure is null
        && _runningState == RunningState.Stopped
        && _inspection.State == LocalizationState.Installed
        && CubeMxCompatibility.Evaluate(_installation).Level == CompatibilityLevel.Verified;

    private void RaiseCommandStates()
    {
        LaunchCommand.RaiseCanExecuteChanged();
        RefreshCommand.RaiseCanExecuteChanged();
        ApplyCommand.RaiseCanExecuteChanged();
        RollbackCommand.RaiseCanExecuteChanged();
    }

    private void AddLog(string level, string message)
    {
        Logs.Insert(0, new LogEntryViewModel(DateTime.Now, level, message));
        while (Logs.Count > 100)
        {
            Logs.RemoveAt(Logs.Count - 1);
        }
    }

    private PatcherSettings LoadSettingsSafely()
    {
        try
        {
            return _settingsStore.Load();
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or JsonException)
        {
            AppLog.Write("WARN", $"读取持久设置失败：{exception.Message}");
            return PatcherSettings.Empty;
        }
    }

    private void PersistOperationOutcome(PatchOperation operation, CubeMxInstallation installation)
    {
        try
        {
            var current = LoadSettingsSafely();
            if (operation == PatchOperation.Apply)
            {
                var normalizedRoot = PatchUpgradeRecovery.TryNormalizeInstallationPath(
                    installation.RootPath,
                    out var root)
                    ? root
                    : installation.RootPath;
                var normalizedVersion = FileVersionSource.NormalizeVersion(installation.Version) ?? "未知";
                _settingsStore.Save(current with
                {
                    LastApplied = new LastAppliedPatchRecord(
                        normalizedRoot,
                        normalizedVersion,
                        _clock.Now)
                });
            }
            else if (operation == PatchOperation.Rollback
                && current.LastApplied is not null
                && PatchUpgradeRecovery.IsSameInstallationPath(
                    current.LastApplied.RootPath,
                    installation.RootPath))
            {
                _settingsStore.Save(current with { LastApplied = null });
            }
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or JsonException)
        {
            AppLog.Write("WARN", $"保存持久设置失败：{exception.Message}");
        }
    }

    private static string SourceToText(DetectionSource source) => source switch
    {
        DetectionSource.EnvironmentVariable => "自动 · 环境变量",
        DetectionSource.Registry => "自动 · 注册表",
        DetectionSource.KnownLocation => "自动 · 常见目录",
        DetectionSource.Manual => "手动选择",
        _ => "未知来源"
    };
}

public sealed record LogEntryViewModel(DateTime Time, string Level, string Message)
{
    public string TimeText => Time.ToString("HH:mm:ss");

    public string LevelColor => Level switch
    {
        "OK" => "#1C7C54",
        "WARN" => "#A96000",
        "ERROR" => "#B42318",
        _ => "#1677A6"
    };
}
