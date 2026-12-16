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
        RefreshCommand = new AsyncRelayCommand(() => RunExclusiveAsync(RefreshDirectoryAsync), () => !IsBusy);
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

    public Task InitializeAsync() => RunExclusiveAsync(() => RefreshStatusAsync(
        _installationPreference?.Read(), fallBackToAutomatic: true));

    public Task SelectManualPathAsync(string path) => RunExclusiveAsync(
        () => RefreshStatusAsync(path, rememberSelection: true), shared: true);

    internal Task SwitchVersionAsync(string path, string? expectedVersion = null) =>
        RunExclusiveAsync(() => RefreshStatusAsync(path, rememberSelection: true, checkedSwitch: true,
            expectedVersion: expectedVersion), shared: true);

    internal Task<CubeMxUpdateCheck> CheckVersionsAsync()
    {
        var selectedPath = _installation?.RootPath;
        return Task.Run(() => CubeMxUpdateCheck.Inspect(_installationDetector, _stateInspector, selectedPath,
            _installationPreference?.ReadPrevious()));
    }

    public Task RefreshSelectedStatusAsync() => RefreshRunningStateAsync(refreshLocalization: true);

    internal async Task<IReadOnlyList<InventoryItem>> ScanVersionsAsync(string? extraParent)
    {
        var check = await CheckVersionsAsync();
        return await Task.Run(() => CubeMxInventory.Scan(_installationDetector, _processStateService, check,
            _installationPreference?.Read(), _installationPreference?.ReadPrevious(), extraParent));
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

    private Task RefreshDirectoryAsync() => _installation is { } selected
        ? RefreshStatusAsync(selected.RootPath, selected.Source)
        : RefreshStatusAsync();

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
        DetectionSourceText = SourceToText(installation.Source);
        CubeVersion = installation.Version;
        ReleaseNotice.SetInstalled(installation.Version);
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
        ReleaseNotice.SetInstalled(null);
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
