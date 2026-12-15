using System.Text;
using STM32CubeMX.ChinesePatcher.Core.Abstractions;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class MainViewModelTests
{
    [TestMethod]
    public async Task RefreshRunningStateAsync_ReenablesApplyAfterCubeMxStops()
    {
        using var install = new TempCubeMxFixture();
        install.WriteExpectedPayload(new FakePayloadProvider());
        File.AppendAllText(
            install.IniPath,
            PatcherPaths.AgentLine(install.RootPath) + Environment.NewLine);
        var processSource = new MutableProcessSource
        {
            Handler = () => new ProcessQueryResult(
                true,
                [new ProcessSnapshot("STM32CubeMX", install.Installation().ExecutablePath)])
        };
        var viewModel = CreateViewModel(processSource);
        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.RollbackCommand.CanExecute(null));
        Assert.IsTrue(viewModel.NeedsRunningStateRefresh);

        processSource.Handler = () => new ProcessQueryResult(true, []);
        await viewModel.RefreshRunningStateAsync();

        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsTrue(viewModel.RollbackCommand.CanExecute(null));
        Assert.IsFalse(viewModel.NeedsRunningStateRefresh);
        Assert.AreEqual("未运行", viewModel.RunningValue);
        Assert.IsTrue(viewModel.Logs.Any(entry => entry.Message.Contains("可以继续操作", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task InitialUnknownState_DoesNotStartContinuousMonitoring()
    {
        using var install = new TempCubeMxFixture();
        var processSource = new MutableProcessSource
        {
            Handler = () => new ProcessQueryResult(false, [], "access denied")
        };
        var viewModel = CreateViewModel(processSource);

        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.NeedsRunningStateRefresh);
        Assert.AreEqual("未知", viewModel.RunningValue);
    }

    [TestMethod]
    public async Task RefreshRunningStateAsync_DoesNotQueryBeforeInstallationIsDetected()
    {
        var processSource = new MutableProcessSource
        {
            Handler = () => throw new InvalidOperationException("不应读取进程")
        };
        var viewModel = CreateViewModel(processSource);

        await viewModel.RefreshRunningStateAsync();

        Assert.AreEqual(0, processSource.ReadCount);
        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task RefreshRunningStateAsync_ContinuesMonitoringAfterTransientQueryFailure()
    {
        using var install = new TempCubeMxFixture();
        var processSource = new MutableProcessSource
        {
            Handler = () => new ProcessQueryResult(
                true,
                [new ProcessSnapshot("STM32CubeMX", install.Installation().ExecutablePath)])
        };
        var viewModel = CreateViewModel(processSource);
        await viewModel.SelectManualPathAsync(install.RootPath);

        processSource.Handler = () => new ProcessQueryResult(false, [], "access denied");
        await viewModel.RefreshRunningStateAsync();

        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsTrue(viewModel.NeedsRunningStateRefresh);
        Assert.AreEqual("未知", viewModel.RunningValue);
        StringAssert.Contains(viewModel.StatusMessage, "无法确认 STM32CubeMX");

        processSource.Handler = () => new ProcessQueryResult(true, []);
        await viewModel.RefreshRunningStateAsync();

        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.NeedsRunningStateRefresh);
    }

    [TestMethod]
    public async Task VerifiedInstallation_ShowsGreenStatusAndEnablesApply()
    {
        using var install = new TempCubeMxFixture();
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: CubeMxCompatibility.LatestValidatedVersion,
            javaVersion: "21.0.10");

        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.AreEqual(CompatibilityLevel.Verified, viewModel.CompatibilityLevel);
        Assert.AreEqual("#1C7C54", viewModel.VersionAccent);
        Assert.AreEqual("#ECF8F1", viewModel.VersionSurface);
        Assert.AreEqual("#1C7C54", viewModel.StatusAccent);
        Assert.AreEqual("#ECF8F1", viewModel.StatusSurface);
        StringAssert.Contains(viewModel.VersionDetail, "已验证兼容");
        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.RollbackCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task UnverifiedVersionWithJava21_ShowsAmberWarningAndAllowsApply()
    {
        using var install = new TempCubeMxFixture();
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "6.20.0",
            javaVersion: "21.0.10");

        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.AreEqual(CompatibilityLevel.UnverifiedAllowed, viewModel.CompatibilityLevel);
        Assert.AreEqual("#A96000", viewModel.VersionAccent);
        Assert.AreEqual("#FFF7E6", viewModel.VersionSurface);
        Assert.AreEqual("#A96000", viewModel.StatusAccent);
        Assert.AreEqual("#FFF7E6", viewModel.StatusSurface);
        StringAssert.Contains(viewModel.VersionDetail, "未验证可启用");
        StringAssert.Contains(viewModel.StatusMessage, "安全降级保护");
        StringAssert.Contains(viewModel.StatusMessage, "一键回退");
        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsTrue(viewModel.Logs.Any(entry =>
            entry.Level == "WARN" && entry.Message.Contains("6.20.0", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task UnsupportedJava_BlocksApplyButPreservesRollbackWhenManagedLineExists()
    {
        using var install = new TempCubeMxFixture();
        install.WriteExpectedPayload(new FakePayloadProvider());
        File.AppendAllText(
            install.IniPath,
            PatcherPaths.AgentLine(install.RootPath) + Environment.NewLine);
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "6.19.0-RC3",
            javaVersion: "17.0.12");

        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.AreEqual(CompatibilityLevel.Blocked, viewModel.CompatibilityLevel);
        Assert.AreEqual("#B42318", viewModel.VersionAccent);
        Assert.AreEqual("#B42318", viewModel.StatusAccent);
        StringAssert.Contains(viewModel.VersionDetail, "JRE 21+");
        StringAssert.Contains(viewModel.StatusMessage, "JRE 21");
        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsTrue(viewModel.RollbackCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task ExternalJavaAgentConflict_BlocksApplyButPreservesRollbackWhenManagedLineExists()
    {
        using var install = new TempCubeMxFixture();
        install.WriteExpectedPayload(new FakePayloadProvider());
        File.AppendAllLines(
            install.IniPath,
            [
                PatcherPaths.AgentLine(install.RootPath),
                @"-javaagent:C:\Other\external-agent.jar"
            ]);
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "6.20.0",
            javaVersion: "21.0.10");

        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.AreEqual(CompatibilityLevel.Blocked, viewModel.CompatibilityLevel);
        Assert.AreEqual("配置冲突", viewModel.LocalizationValue);
        Assert.AreEqual("#B42318", viewModel.StatusAccent);
        StringAssert.Contains(viewModel.StatusMessage, "-javaagent");
        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsTrue(viewModel.RollbackCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task ApplyAndUpgradeRebuild_PromptsRecoveryOnRestartAndRestoresViaApplyCommand()
    {
        using var install = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        var processSource = new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) };

        var firstViewModel = CreateViewModel(
            processSource,
            productVersion: "6.18.1-RC2",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);
        await firstViewModel.InitializeAsync();
        await firstViewModel.ApplyCommand.ExecuteAsync();

        var savedBeforeUpgrade = settingsScope.Store.Load().LastApplied;
        Assert.IsNotNull(savedBeforeUpgrade);
        Assert.AreEqual(install.RootPath, savedBeforeUpgrade.RootPath);
        Assert.AreEqual("6.18.1-RC2", savedBeforeUpgrade.Version);
        Assert.IsFalse(firstViewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("已汉化", firstViewModel.LocalizationValue);

        SimulateCubeMxUpgradeRebuild(install);

        var restartedViewModel = CreateViewModel(
            processSource,
            productVersion: "6.19.0-RC3",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);
        await restartedViewModel.InitializeAsync();

        Assert.IsTrue(restartedViewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键恢复", restartedViewModel.ApplyButtonText);
        Assert.AreEqual("补丁已丢失", restartedViewModel.LocalizationValue);
        Assert.AreEqual("#A96000", restartedViewModel.LocalizationAccent);
        Assert.AreEqual("#A96000", restartedViewModel.StatusAccent);
        StringAssert.Contains(restartedViewModel.StatusMessage, "6.18.1-RC2");
        StringAssert.Contains(restartedViewModel.StatusMessage, "6.19.0-RC3");
        StringAssert.Contains(restartedViewModel.StatusMessage, "一键恢复");
        Assert.IsTrue(restartedViewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(restartedViewModel.RollbackCommand.CanExecute(null));
        Assert.IsFalse(Directory.Exists(PatcherPaths.LocalizationDirectory(install.RootPath)));
        Assert.IsTrue(restartedViewModel.Logs.Any(entry =>
            entry.Level == "WARN" && entry.Message.Contains("6.19.0-RC3", StringComparison.Ordinal)));

        await restartedViewModel.ApplyCommand.ExecuteAsync();

        Assert.IsFalse(restartedViewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("重新汉化", restartedViewModel.ApplyButtonText);
        Assert.AreEqual("已汉化", restartedViewModel.LocalizationValue);
        Assert.IsTrue(restartedViewModel.RollbackCommand.CanExecute(null));
        var savedAfterRestore = settingsScope.Store.Load().LastApplied;
        Assert.IsNotNull(savedAfterRestore);
        Assert.AreEqual("6.19.0-RC3", savedAfterRestore.Version);
        Assert.AreEqual(
            LocalizationState.Installed,
            new PatchStateInspector(new FakePayloadProvider()).Inspect(
                install.Installation() with { Version = "6.19.0-RC3" }).State);
    }

    [TestMethod]
    public async Task RefreshCommand_DetectsUpgradeLostPatchAfterInPlaceUpgrade()
    {
        using var install = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        var versionSource = new MutableVersionSource { ProductVersion = "6.18.1-RC2" };
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            versionSource: versionSource,
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);

        await viewModel.InitializeAsync();
        await viewModel.ApplyCommand.ExecuteAsync();

        SimulateCubeMxUpgradeRebuild(install);
        versionSource.ProductVersion = "6.19.0-RC3";

        await viewModel.RefreshCommand.ExecuteAsync();

        Assert.IsTrue(viewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键恢复", viewModel.ApplyButtonText);
        Assert.AreEqual("补丁已丢失", viewModel.LocalizationValue);
        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task Rollback_ClearsPersistedSettingSoSubsequentRestartAndUpgradeDoNotPrompt()
    {
        using var install = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        var processSource = new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) };
        var viewModel = CreateViewModel(
            processSource,
            productVersion: "6.18.1-RC2",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);

        await viewModel.InitializeAsync();
        await viewModel.ApplyCommand.ExecuteAsync();
        Assert.IsNotNull(settingsScope.Store.Load().LastApplied);

        await viewModel.RollbackCommand.ExecuteAsync();
        Assert.IsNull(settingsScope.Store.Load().LastApplied);
        Assert.IsFalse(viewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键汉化", viewModel.ApplyButtonText);

        SimulateCubeMxUpgradeRebuild(install);

        var restartedViewModel = CreateViewModel(
            processSource,
            productVersion: "6.19.0-RC3",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);
        await restartedViewModel.InitializeAsync();

        Assert.IsFalse(restartedViewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键汉化", restartedViewModel.ApplyButtonText);
        Assert.AreEqual("未汉化", restartedViewModel.LocalizationValue);
        Assert.AreEqual("#1C7C54", restartedViewModel.StatusAccent);
    }

    [TestMethod]
    public async Task UpgradeToUnverifiedVersionWithJava21_CombinesRecoveryAndSafeFallbackGuidance()
    {
        using var install = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        settingsScope.Store.Save(new PatcherSettings(
            1,
            new LastAppliedPatchRecord(
                install.RootPath,
                "6.19.0-RC3",
                new DateTimeOffset(2026, 8, 10, 0, 0, 0, TimeSpan.Zero))));
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "6.20.0",
            javaVersion: "21.0.10",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);

        await viewModel.InitializeAsync();

        Assert.AreEqual(CompatibilityLevel.UnverifiedAllowed, viewModel.CompatibilityLevel);
        Assert.IsTrue(viewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键恢复", viewModel.ApplyButtonText);
        Assert.AreEqual("#A96000", viewModel.StatusAccent);
        StringAssert.Contains(viewModel.StatusMessage, "6.19.0-RC3");
        StringAssert.Contains(viewModel.StatusMessage, "6.20.0");
        StringAssert.Contains(viewModel.StatusMessage, "安全降级保护");
        StringAssert.Contains(viewModel.StatusMessage, "一键回退");
        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task UpgradeRecovery_BlocksWhileCubeMxRunningAndReenablesAfterExit()
    {
        using var install = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        settingsScope.Store.Save(new PatcherSettings(
            1,
            new LastAppliedPatchRecord(
                install.RootPath,
                "6.18.1-RC2",
                new DateTimeOffset(2026, 8, 10, 0, 0, 0, TimeSpan.Zero))));
        var processSource = new MutableProcessSource
        {
            Handler = () => new ProcessQueryResult(
                true,
                [new ProcessSnapshot("STM32CubeMX", install.Installation().ExecutablePath)])
        };
        var viewModel = CreateViewModel(
            processSource,
            productVersion: "6.19.0-RC3",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);

        await viewModel.InitializeAsync();

        Assert.IsTrue(viewModel.IsUpgradeRecoveryAvailable);
        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsTrue(viewModel.NeedsRunningStateRefresh);
        Assert.AreEqual("#B42318", viewModel.StatusAccent);
        StringAssert.Contains(viewModel.StatusMessage, "6.19.0-RC3");
        StringAssert.Contains(viewModel.StatusMessage, "正在运行");

        processSource.Handler = () => new ProcessQueryResult(true, []);
        await viewModel.RefreshRunningStateAsync();

        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.NeedsRunningStateRefresh);
        Assert.AreEqual("一键恢复", viewModel.ApplyButtonText);
        Assert.AreEqual("#A96000", viewModel.StatusAccent);
        StringAssert.Contains(viewModel.StatusMessage, "一键恢复");
    }

    [TestMethod]
    public async Task UpgradeRecovery_BlocksOnExternalJavaAgentConflictAndUnsupportedJava()
    {
        using var install = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        settingsScope.Store.Save(new PatcherSettings(
            1,
            new LastAppliedPatchRecord(
                install.RootPath,
                "6.18.1-RC2",
                new DateTimeOffset(2026, 8, 10, 0, 0, 0, TimeSpan.Zero))));

        File.AppendAllText(
            install.IniPath,
            @"-javaagent:C:\Other\external-agent.jar" + Environment.NewLine,
            new UTF8Encoding(false));
        var conflictViewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "6.19.0-RC3",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);
        await conflictViewModel.InitializeAsync();

        Assert.IsFalse(conflictViewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual(CompatibilityLevel.Blocked, conflictViewModel.CompatibilityLevel);
        Assert.AreEqual("配置冲突", conflictViewModel.LocalizationValue);
        Assert.IsFalse(conflictViewModel.ApplyCommand.CanExecute(null));

        SimulateCubeMxUpgradeRebuild(install);
        var unsupportedJavaViewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "7.0.0",
            javaVersion: "17.0.12",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store);
        await unsupportedJavaViewModel.InitializeAsync();

        Assert.AreEqual(CompatibilityLevel.Blocked, unsupportedJavaViewModel.CompatibilityLevel);
        Assert.IsFalse(unsupportedJavaViewModel.ApplyCommand.CanExecute(null));
        Assert.AreEqual("#B42318", unsupportedJavaViewModel.StatusAccent);
        StringAssert.Contains(unsupportedJavaViewModel.StatusMessage, "JRE 21");
    }

    [TestMethod]
    public async Task UpgradeRecovery_FailedApplyPreservesPersistedRecordAndDifferentPathDoesNotPrompt()
    {
        using var install = new TempCubeMxFixture();
        using var otherInstall = new TempCubeMxFixture();
        using var settingsScope = new TempSettingsScope();
        settingsScope.Store.Save(new PatcherSettings(
            1,
            new LastAppliedPatchRecord(
                install.RootPath,
                "6.18.1-RC2",
                new DateTimeOffset(2026, 8, 10, 0, 0, 0, TimeSpan.Zero))));
        var coordinator = new StubOperationCoordinator(
            (_, _) => OperationResult.Failure("已取消管理员授权。"));
        var viewModel = CreateViewModel(
            new MutableProcessSource { Handler = () => new ProcessQueryResult(true, []) },
            productVersion: "6.19.0-RC3",
            knownLocations: [install.RootPath],
            settingsStore: settingsScope.Store,
            operationCoordinator: coordinator);

        await viewModel.InitializeAsync();
        await viewModel.ApplyCommand.ExecuteAsync();

        Assert.AreEqual(1, coordinator.CallCount);
        Assert.AreEqual(PatchOperation.Apply, coordinator.LastOperation);
        var persisted = settingsScope.Store.Load().LastApplied;
        Assert.IsNotNull(persisted);
        Assert.AreEqual("6.18.1-RC2", persisted.Version);
        Assert.IsTrue(viewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键恢复", viewModel.ApplyButtonText);

        await viewModel.SelectManualPathAsync(otherInstall.RootPath);

        Assert.IsFalse(viewModel.IsUpgradeRecoveryAvailable);
        Assert.AreEqual("一键汉化", viewModel.ApplyButtonText);
        Assert.AreEqual("未汉化", viewModel.LocalizationValue);
    }

    private static void SimulateCubeMxUpgradeRebuild(TempCubeMxFixture install)
    {
        var localizationRoot = Path.Combine(install.RootPath, "localization");
        if (Directory.Exists(localizationRoot))
        {
            Directory.Delete(localizationRoot, recursive: true);
        }

        File.WriteAllText(install.IniPath, "-Dfile.encoding=UTF8\n", new UTF8Encoding(false));
    }

    private static MainViewModel CreateViewModel(
        IProcessSource processSource,
        string productVersion = "6.18.1-RC2",
        string javaVersion = "21.0.10",
        IVersionSource? versionSource = null,
        IEnumerable<string>? knownLocations = null,
        IPatcherSettingsStore? settingsStore = null,
        IOperationCoordinator? operationCoordinator = null)
    {
        var payloadProvider = new FakePayloadProvider();
        var processStateService = new ProcessStateService(processSource);
        var stateInspector = new PatchStateInspector(payloadProvider);
        var clock = new FixedClock(new DateTimeOffset(2026, 8, 10, 0, 0, 0, TimeSpan.Zero));
        var patchService = new PatchService(
            payloadProvider,
            processStateService,
            stateInspector,
            clock);
        return new MainViewModel(
            new InstallationDetector(
                new FakeEnvironmentSource(),
                new FakeRegistrySource(),
                versionSource ?? new FakeVersionSource
                {
                    ProductVersion = productVersion,
                    JavaVersion = javaVersion
                },
                knownLocations ?? []),
            processStateService,
            stateInspector,
            operationCoordinator ?? new OperationCoordinator(patchService),
            settingsStore,
            clock);
    }

    private sealed class MutableProcessSource : IProcessSource
    {
        public required Func<ProcessQueryResult> Handler { get; set; }

        public int ReadCount { get; private set; }

        public ProcessQueryResult ReadProcesses()
        {
            ReadCount++;
            return Handler();
        }
    }

    private sealed class MutableVersionSource : IVersionSource
    {
        public string ProductVersion { get; set; } = "6.18.1-RC2";

        public string JavaVersion { get; set; } = "21.0.10";

        public string ReadProductVersion(string executablePath) => ProductVersion;

        public string ReadJavaVersion(string rootPath) => JavaVersion;
    }

    private sealed class StubOperationCoordinator(
        Func<PatchOperation, CubeMxInstallation, OperationResult> handler) : IOperationCoordinator
    {
        public int CallCount { get; private set; }

        public PatchOperation? LastOperation { get; private set; }

        public Task<OperationResult> ExecuteAsync(
            PatchOperation operation,
            CubeMxInstallation installation,
            IProgress<OperationProgress>? progress,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastOperation = operation;
            return Task.FromResult(handler(operation, installation));
        }
    }

    private sealed class TempSettingsScope : IDisposable
    {
        private readonly string _directory;

        public TempSettingsScope()
        {
            _directory = Path.Combine(
                Path.GetTempPath(),
                "STM32CubeMX-Chinese-Patcher.Tests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            Store = new JsonPatcherSettingsStore(Path.Combine(_directory, "settings.json"));
        }

        public JsonPatcherSettingsStore Store { get; }

        public void Dispose()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
    }
}
