using System.Diagnostics;
using STM32CubeMX.ChinesePatcher.Core.Abstractions;
using STM32CubeMX.ChinesePatcher.Core.Models;
using STM32CubeMX.ChinesePatcher.Core.Services;
using STM32CubeMX.ChinesePatcher.Services;
using STM32CubeMX.ChinesePatcher.Tests.Support;
using STM32CubeMX.ChinesePatcher.ViewModels;

namespace STM32CubeMX.ChinesePatcher.Tests;

[TestClass]
public sealed class UpdateAssistantTests
{
    [TestMethod]
    public async Task InitializeAndRefresh_KeepManualInstallationSeparateFromRunningAutomaticInstallation()
    {
        using var automatic = new TempCubeMxFixture();
        using var manual = new TempCubeMxFixture(pathSuffix: " 中文");
        EnablePatch(manual);
        var preferencePath = Path.Combine(automatic.RootPath, "settings", "selected-installation.txt");
        var environment = new FakeEnvironmentSource { Handler = _ => automatic.RootPath };
        var processes = new FakeProcessSource(new ProcessQueryResult(
            true, [new ProcessSnapshot("STM32CubeMX", automatic.Installation().ExecutablePath)]));

        var firstWindow = CreateViewModel(processes, environment: environment,
            preference: new InstallationPreference(preferencePath));
        await firstWindow.InitializeAsync();
        Assert.AreEqual(automatic.RootPath, firstWindow.PathDisplay);
        Assert.AreEqual("运行中", firstWindow.RunningValue);
        Assert.AreEqual("未汉化", firstWindow.LocalizationValue);

        await firstWindow.SelectManualPathAsync(manual.RootPath);
        var reopened = CreateViewModel(processes, environment: environment,
            preference: new InstallationPreference(preferencePath));
        await reopened.InitializeAsync();
        await reopened.RefreshCommand.ExecuteAsync();

        Assert.AreEqual(manual.RootPath, reopened.PathDisplay);
        Assert.AreEqual("未运行", reopened.RunningValue);
        Assert.AreEqual("已汉化", reopened.LocalizationValue);
        Assert.IsTrue(reopened.ApplyCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task InitializeAsync_MissingRememberedDirectoryFallsBackToAutoDetection()
    {
        using var automatic = new TempCubeMxFixture();
        var preference = new InstallationPreference(Path.Combine(automatic.RootPath, "selected-installation.txt"));
        preference.Save(Path.Combine(automatic.RootPath, "removed-installation"));
        var viewModel = CreateViewModel(StoppedProcessSource(), preference: preference,
            environment: new FakeEnvironmentSource { Handler = _ => automatic.RootPath });

        await viewModel.InitializeAsync();

        Assert.AreEqual(automatic.RootPath, viewModel.PathDisplay);
        Assert.AreEqual("自动 · 环境变量", viewModel.DetectionSourceText);
        Assert.AreEqual(automatic.RootPath, (await viewModel.CheckVersionsAsync()).CurrentPath);
    }

    [TestMethod]
    public async Task RefreshSelectedStatusAsync_RefreshesLocalizationEvenWhenProcessStateIsUnchanged()
    {
        using var install = new TempCubeMxFixture();
        var viewModel = CreateViewModel(StoppedProcessSource());
        await viewModel.SelectManualPathAsync(install.RootPath);

        EnableOldPayload(install);
        await viewModel.RefreshSelectedStatusAsync();

        Assert.AreEqual("需要更新", viewModel.LocalizationValue);
        Assert.AreEqual("更新汉化", viewModel.ApplyButtonText);
        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.LaunchCommand.CanExecute(null));
        Assert.IsTrue(viewModel.RollbackCommand.CanExecute(null));

        install.WriteExpectedPayload(new FakePayloadProvider());
        File.WriteAllText(install.IniPath, "-Dfile.encoding=UTF8\n");
        await viewModel.RefreshSelectedStatusAsync();

        Assert.AreEqual("未汉化", viewModel.LocalizationValue);
        Assert.AreEqual(install.RootPath, viewModel.PathDisplay);
    }

    [TestMethod]
    public async Task ApplyAndRollback_KeepTheInstallationSelectedBeforeOperation()
    {
        using var install = new TempCubeMxFixture();
        using var other = new TempCubeMxFixture();
        var path = install.RootPath;
        var viewModel = CreateViewModel(StoppedProcessSource(), environment: new FakeEnvironmentSource
        {
            Handler = _ => path
        });
        await viewModel.InitializeAsync();
        var source = viewModel.DetectionSourceText;
        path = other.RootPath;

        await viewModel.ApplyCommand.ExecuteAsync();

        Assert.AreEqual(install.RootPath, viewModel.PathDisplay);
        Assert.AreEqual(source, viewModel.DetectionSourceText);
        Assert.AreEqual("已汉化", viewModel.LocalizationValue);
        Assert.IsTrue(viewModel.LaunchCommand.CanExecute(null));

        await viewModel.RollbackCommand.ExecuteAsync();

        Assert.AreEqual(install.RootPath, viewModel.PathDisplay);
        Assert.AreEqual("未汉化", viewModel.LocalizationValue);
        Assert.IsFalse(File.Exists(PatcherPaths.AgentPath(other.RootPath)));
    }

    [TestMethod]
    public async Task CompatibleWithoutPatch_CanApplyButCannotLaunch()
    {
        using var install = new TempCubeMxFixture();
        var viewModel = CreateViewModel(StoppedProcessSource(),
            _ => Assert.Fail("不能启动未启用汉化的安装。"));
        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.AreEqual("JRE 21.0.10 · 已验证兼容", viewModel.VersionDetail);
        Assert.AreEqual("未汉化", viewModel.LocalizationValue);
        Assert.AreEqual("一键汉化", viewModel.ApplyButtonText);
        Assert.IsTrue(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.LaunchCommand.CanExecute(null));
        await viewModel.LaunchAsync();
    }

    [TestMethod]
    public async Task LaunchAsync_UsesNativeExecutableAndLeavesPatchFilesUnchanged()
    {
        using var install = new TempCubeMxFixture(pathSuffix: " 路径带空格");
        EnablePatch(install);
        var files = new[]
        {
            install.IniPath, PatcherPaths.AgentPath(install.RootPath), PatcherPaths.DictionaryPath(install.RootPath)
        };
        var originalBytes = files.Select(File.ReadAllBytes).ToArray();
        var processSource = StoppedProcessSource();
        var launchCount = 0;
        var viewModel = CreateViewModel(processSource, info =>
        {
            launchCount++;
            Assert.AreEqual(install.Installation().ExecutablePath, info.FileName);
            Assert.AreEqual(install.RootPath, info.WorkingDirectory);
            Assert.IsFalse(info.UseShellExecute);
            Assert.IsEmpty(info.Arguments);
            Assert.IsEmpty(info.ArgumentList);
            processSource.Handler = () => new ProcessQueryResult(
                true, [new ProcessSnapshot("STM32CubeMX", info.FileName)]);
        });
        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.IsTrue(viewModel.LaunchCommand.CanExecute(null));
        await viewModel.LaunchAsync();
        Assert.AreEqual(1, launchCount);
        Assert.AreEqual("运行中", viewModel.RunningValue);
        Assert.IsFalse(viewModel.LaunchCommand.CanExecute(null));
        Assert.IsFalse(viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.RollbackCommand.CanExecute(null));
        Assert.IsTrue(viewModel.NeedsRunningStateRefresh);
        for (var index = 0; index < files.Length; index++)
        {
            CollectionAssert.AreEqual(originalBytes[index], File.ReadAllBytes(files[index]));
        }

        processSource.Handler = () => new ProcessQueryResult(true, []);
        await viewModel.RefreshRunningStateAsync();
        Assert.IsTrue(viewModel.LaunchCommand.CanExecute(null));
        Assert.IsTrue(viewModel.RollbackCommand.CanExecute(null));
    }

    [TestMethod]
    [DataRow("6.18.0-RC9", "21.0.10")]
    [DataRow("6.18.0-RC3", "17.0.10")]
    public async Task IncompatibleWithManagedPatch_CanRollbackButCannotLaunch(string version, string javaVersion)
    {
        using var install = new TempCubeMxFixture();
        EnablePatch(install);
        var viewModel = CreateViewModel(StoppedProcessSource(), versions: new FakeVersionSource
        {
            ProductVersion = version,
            JavaVersion = javaVersion
        });
        await viewModel.SelectManualPathAsync(install.RootPath);

        Assert.AreEqual(javaVersion.StartsWith("21"), viewModel.ApplyCommand.CanExecute(null));
        Assert.IsFalse(viewModel.LaunchCommand.CanExecute(null));
        Assert.IsTrue(viewModel.RollbackCommand.CanExecute(null));
    }

    [TestMethod]
    [DataRow("运行中")]
    [DataRow("未知")]
    [DataRow("配置异常")]
    [DataRow("需要更新")]
    [DataRow("配置冲突")]
    public async Task LaunchAsync_RechecksStateBeforeStarting(string blockedState)
    {
        using var install = new TempCubeMxFixture();
        EnablePatch(install);
        var processSource = StoppedProcessSource();
        var launchCount = 0;
        var viewModel = CreateViewModel(processSource, _ => launchCount++);
        await viewModel.SelectManualPathAsync(install.RootPath);
        Assert.IsTrue(viewModel.LaunchCommand.CanExecute(null));

        switch (blockedState)
        {
            case "运行中":
                processSource.Handler = () => new ProcessQueryResult(
                    true, [new ProcessSnapshot("STM32CubeMX", install.Installation().ExecutablePath)]);
                break;
            case "未知":
                processSource.Handler = () => new ProcessQueryResult(false, [], "access denied");
                break;
            case "配置异常":
                File.Delete(PatcherPaths.AgentPath(install.RootPath));
                break;
            case "需要更新":
                File.WriteAllText(PatcherPaths.AgentPath(install.RootPath), "old patch");
                break;
            case "配置冲突":
                File.WriteAllText(install.IniPath, "-Dfile.encoding=UTF8\n");
                File.WriteAllText(PatcherPaths.AgentPath(install.RootPath), "unmanaged file");
                break;
        }

        await viewModel.LaunchAsync();

        Assert.AreEqual(0, launchCount);
        Assert.IsFalse(viewModel.LaunchCommand.CanExecute(null));
        Assert.IsTrue(blockedState == viewModel.RunningValue || blockedState == viewModel.LocalizationValue);
    }

    [TestMethod]
    public async Task LaunchAsync_ProcessStartFailureOffersNativeEntryAndDoesNotRollback()
    {
        using var install = new TempCubeMxFixture();
        EnablePatch(install);
        var ini = File.ReadAllBytes(install.IniPath);
        var viewModel = CreateViewModel(StoppedProcessSource(),
            _ => throw new InvalidOperationException("启动程序不可用"));
        await viewModel.SelectManualPathAsync(install.RootPath);

        await viewModel.LaunchAsync();

        Assert.IsFalse(viewModel.IsBusy);
        StringAssert.Contains(viewModel.StatusMessage, "CubeMX 原有启动方式");
        CollectionAssert.AreEqual(ini, File.ReadAllBytes(install.IniPath));
        await viewModel.RefreshRunningStateAsync();
        Assert.IsTrue(viewModel.LaunchCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task CheckVersions_InspectsBothDirectoriesWithoutChangingSelection()
    {
        using var selected = new TempCubeMxFixture();
        using var other = new TempCubeMxFixture();
        EnablePatch(other);
        var preference = new InstallationPreference(Path.Combine(selected.RootPath, "preference.txt"));
        var vm = CreateViewModel(StoppedProcessSource(), environment: new FakeEnvironmentSource
        {
            Handler = _ => other.RootPath
        }, preference: preference);
        await vm.SelectManualPathAsync(selected.RootPath);
        var result = await vm.CheckVersionsAsync();
        Assert.AreEqual(LocalizationState.NotInstalled, result.Selected?.Patch.State);
        Assert.AreEqual(LocalizationState.Installed, result.Automatic?.Patch.State);
        Assert.AreEqual(other.RootPath, result.Automatic?.Installation.RootPath);
        Assert.AreEqual(selected.RootPath, vm.PathDisplay);
        Assert.AreEqual(selected.RootPath, preference.Read());
        await vm.SelectManualPathAsync(other.RootPath);
        Assert.IsNull((await vm.CheckVersionsAsync()).Automatic);
    }

    [TestMethod]
    public async Task SwitchVersion_RestoresSelectionAcrossRestartsWithoutChangingInstallations()
    {
        using var first = new TempCubeMxFixture(pathSuffix: " 日用");
        using var second = new TempCubeMxFixture(pathSuffix: " 新版");
        AddRuntimeFiles(first);
        AddRuntimeFiles(second);
        EnablePatch(first);
        var ini1 = File.ReadAllBytes(first.IniPath);
        var ini2 = File.ReadAllBytes(second.IniPath);
        var settings = Path.Combine(first.RootPath, "settings.txt");
        var environment = new FakeEnvironmentSource { Handler = _ => first.RootPath };
        MainViewModel Open() => CreateViewModel(StoppedProcessSource(), environment: environment,
            preference: new InstallationPreference(settings));

        var vm = Open();
        await vm.InitializeAsync();
        await vm.SwitchVersionAsync(second.RootPath);
        Assert.AreEqual(second.RootPath, vm.PathDisplay);
        Assert.AreEqual("未汉化", vm.LocalizationValue);
        var reopened = Open();
        await reopened.InitializeAsync();
        var check = await reopened.CheckVersionsAsync();
        Assert.AreEqual(second.RootPath, check.Selected?.Installation.RootPath);
        Assert.IsNull(check.ProtectedPath);
        CollectionAssert.Contains(check.PoolPaths, first.RootPath);
        Assert.AreEqual(first.RootPath, check.Automatic?.Installation.RootPath);
        await reopened.SwitchVersionAsync(first.RootPath, "6.18.0-RC3");
        Assert.AreEqual("已汉化", reopened.LocalizationValue);
        await reopened.SwitchVersionAsync(first.RootPath);
        CollectionAssert.Contains((await reopened.CheckVersionsAsync()).PoolPaths, second.RootPath);
        await reopened.SwitchVersionAsync(second.RootPath);
        Assert.AreEqual(first.RootPath, new InstallationPreference(settings).ReadPrevious());
        CollectionAssert.AreEqual(ini1, File.ReadAllBytes(first.IniPath));
        CollectionAssert.AreEqual(ini2, File.ReadAllBytes(second.IniPath));
    }

    [TestMethod]
    [DataRow("missing")]
    [DataRow("database")]
    [DataRow("version")]
    [DataRow("locked")]
    [DataRow("conflict")]
    public async Task SwitchVersion_FailuresKeepActivePath(string failure)
    {
        using var original = new TempCubeMxFixture();
        using var target = new TempCubeMxFixture();
        var settings = Path.Combine(original.RootPath, "selection.txt");
        var preference = new InstallationPreference(settings);
        var vm = CreateViewModel(StoppedProcessSource(), preference: preference);
        await vm.SelectManualPathAsync(original.RootPath);
        AddRuntimeFiles(target);
        if (failure == "database") File.Delete(Path.Combine(target.RootPath, "db", "mcu", "families.xml"));
        if (failure == "conflict") File.AppendAllLines(target.IniPath, ["-javaagent:other.jar"]);
        using var held = failure == "locked" ? File.Open(settings + ".lock", FileMode.Create, FileAccess.Write, FileShare.None) : null;
        await vm.SwitchVersionAsync(failure == "missing" ? Path.Combine(target.RootPath, "absent") : target.RootPath,
            failure == "version" ? "6.19.0-RC3" : "6.18.0-RC3");
        StringAssert.Contains(vm.StatusMessage, "未切换目录");
        Assert.AreEqual(original.RootPath, vm.PathDisplay);
        Assert.AreEqual(original.RootPath, preference.Read());
        Assert.IsNull(preference.ReadPrevious());
        Assert.IsFalse(vm.IsBusy);
    }

    [TestMethod]
    [DataRow("apply")]
    [DataRow("update")]
    [DataRow("rollback")]
    [DataRow("failure")]
    [DataRow("switch")]
    public async Task BusyOperationRejectsOverlappingSelectionAndOtherWindow(string mode)
    {
        using var a = new TempCubeMxFixture();
        using var b = new TempCubeMxFixture();
        AddRuntimeFiles(b);
        if (mode == "update") EnableOldPayload(a);
        if (mode is "rollback" or "switch") EnablePatch(a);
        var iniB = File.ReadAllBytes(b.IniPath);
        var settings = Path.Combine(a.RootPath, "selection.txt");
        var preference = new InstallationPreference(settings);
        var processes = StoppedProcessSource();
        var vm = CreateViewModel(processes, preference: preference);
        await vm.SelectManualPathAsync(a.RootPath);
        var other = CreateViewModel(StoppedProcessSource(), preference: new InstallationPreference(settings));
        await other.InitializeAsync();

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        processes.Handler = () =>
        {
            entered.TrySetResult();
            if (!resume.Wait(TimeSpan.FromSeconds(8))) throw new TimeoutException();
            return new ProcessQueryResult(mode != "failure", []);
        };
        var pending = mode == "switch" ? vm.SwitchVersionAsync(b.RootPath)
            : (mode == "rollback" ? vm.RollbackCommand : vm.ApplyCommand).ExecuteAsync();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(4));
            Assert.IsTrue(vm.IsBusy);
            Assert.IsFalse(vm.CanBrowse);
            Assert.IsFalse(vm.ApplyCommand.CanExecute(null));
            Assert.IsFalse(vm.RollbackCommand.CanExecute(null));
            Assert.IsFalse(vm.LaunchCommand.CanExecute(null));
            await vm.SwitchVersionAsync(b.RootPath);
            await vm.SelectManualPathAsync(b.RootPath);
            await vm.RefreshSelectedStatusAsync();
            await other.SwitchVersionAsync(b.RootPath);
            StringAssert.Contains(other.StatusMessage, "操作锁");
            Assert.AreEqual(a.RootPath, preference.Read());
            Assert.IsNull(preference.ReadPrevious());
            Assert.IsTrue(vm.IsBusy);
        }
        finally
        {
            resume.Set();
            await pending;
        }
        Assert.AreEqual(mode == "switch" ? b.RootPath : a.RootPath, vm.PathDisplay);
        Assert.AreEqual(vm.PathDisplay, preference.Read());
        if (mode == "failure") Assert.IsFalse(File.Exists(PatcherPaths.AgentPath(a.RootPath)));
        if (mode is "update" or "apply") Assert.AreEqual("已汉化", vm.LocalizationValue);
        if (mode == "rollback") Assert.AreEqual("未汉化", vm.LocalizationValue);
        await other.SwitchVersionAsync(b.RootPath);
        Assert.AreEqual(b.RootPath, other.PathDisplay);
        Assert.AreEqual(a.RootPath, preference.ReadPrevious());
        CollectionAssert.AreEqual(iniB, File.ReadAllBytes(b.IniPath));
    }

    [TestMethod]
    public async Task StaleWindowPreservesMostRecentSelectionAsPrevious()
    {
        using var a = new TempCubeMxFixture();
        using var b = new TempCubeMxFixture();
        using var c = new TempCubeMxFixture();
        var preference = new InstallationPreference(Path.Combine(a.RootPath, "settings.txt"));
        var first = CreateViewModel(StoppedProcessSource(), preference: preference);
        var second = CreateViewModel(StoppedProcessSource(), preference: preference);
        await first.SelectManualPathAsync(a.RootPath);
        await second.InitializeAsync();
        await first.SelectManualPathAsync(b.RootPath);
        await second.SelectManualPathAsync(c.RootPath);
        Assert.AreEqual(c.RootPath, preference.Read());
        Assert.AreEqual(b.RootPath, preference.ReadPrevious());
    }

    [TestMethod]
    public async Task CandidateMaintenanceDoesNotRotateAndActivationPersistsAllThreeSlots()
    {
        using var a = new TempCubeMxFixture();
        using var b = new TempCubeMxFixture();
        using var c = new TempCubeMxFixture();
        foreach (var install in new[] { a, b, c }) { AddRuntimeFiles(install); EnablePatch(install); }
        var preference = new InstallationPreference(Path.Combine(a.RootPath, "queue-test.txt"));
        var vm = CreateViewModel(StoppedProcessSource(), preference: preference);
        await vm.SelectManualPathAsync(a.RootPath);
        await vm.OpenMaintenanceAsync(b.RootPath);
        Assert.AreEqual(a.RootPath, (await vm.CheckVersionsAsync()).CurrentPath);
        Assert.IsNull(preference.ReadQueue());

        await vm.PromoteVersionAsync(b.RootPath, "6.19.0-RC3");
        Assert.IsNull(preference.ReadQueue());
        await vm.PromoteVersionAsync(b.RootPath, "6.18.0-RC3");
        Assert.AreEqual(a.RootPath, preference.ReadQueue()!.Protected);

        var iniBefore = File.ReadAllBytes(c.IniPath);
        await vm.PromoteVersionAsync(c.RootPath, "6.18.0-RC3");
        var reopened = CreateViewModel(StoppedProcessSource(), preference: preference);
        await reopened.InitializeAsync();
        var check = await reopened.CheckVersionsAsync();
        Assert.AreEqual(c.RootPath, check.CurrentPath);
        Assert.AreEqual(b.RootPath, check.ProtectedPath);
        CollectionAssert.AreEqual(new[] { a.RootPath }, check.PoolPaths);
        CollectionAssert.AreEqual(iniBefore, File.ReadAllBytes(c.IniPath));
    }

    [TestMethod]
    [DataRow("missing-current", true)]
    [DataRow("missing-protection", false)]
    [DataRow("outdated-patch", false)]
    [DataRow("rollback-patch", false)]
    [DataRow("foreign-agent", true)]
    [DataRow("unknown-running", false)]
    public async Task QueueRecoversOnlyForConfirmedFailureWithUsableProtection(string scenario, bool recovers)
    {
        using var current = new TempCubeMxFixture();
        using var protection = new TempCubeMxFixture();
        foreach (var install in new[] { current, protection }) { AddRuntimeFiles(install); EnablePatch(install); }
        var preference = new InstallationPreference(Path.Combine(protection.RootPath, "queue-test.txt"));
        preference.SaveQueue(VersionQueue.Change(current.RootPath, protection.RootPath, []));
        if (scenario is "missing-current" or "missing-protection") File.Delete(current.IniPath);
        if (scenario == "missing-protection") File.Delete(protection.IniPath);
        if (scenario == "outdated-patch") File.WriteAllText(PatcherPaths.AgentPath(current.RootPath), "older payload");
        if (scenario == "rollback-patch") File.WriteAllText(current.IniPath, "-Dfile.encoding=UTF8\r\n");
        if (scenario == "foreign-agent") File.AppendAllLines(current.IniPath, ["-javaagent:other.jar"]);
        var processes = StoppedProcessSource();
        if (scenario == "unknown-running") processes.Handler = () => new ProcessQueryResult(false, []);
        var launchCount = 0;
        var vm = CreateViewModel(processes, _ => launchCount++, preference: preference);
        await vm.InitializeAsync();
        var result = preference.ReadQueue()!;
        Assert.AreEqual(recovers ? protection.RootPath : current.RootPath, result.Current);
        Assert.AreEqual(recovers ? null : protection.RootPath, result.Protected);
        if (recovers)
        {
            StringAssert.Contains(vm.StatusMessage, "未启动 CubeMX");
            CollectionAssert.Contains(result.Pool, current.RootPath);
            await vm.RefreshCommand.ExecuteAsync();
            Assert.AreEqual(protection.RootPath, preference.ReadQueue()!.Current);
        }
        Assert.AreEqual(0, launchCount);
    }

    [TestMethod]
    public async Task HealthyCurrentAndProtectionCanSwitchBackAndForthWithoutLaunching()
    {
        using var old = new TempCubeMxFixture();
        using var newer = new TempCubeMxFixture();
        using var pooled = new TempCubeMxFixture();
        foreach (var install in new[] { old, newer }) { AddRuntimeFiles(install); EnablePatch(install); }
        var preference = new InstallationPreference(Path.Combine(old.RootPath, "queue-test.txt"));
        preference.SaveQueue(VersionQueue.Change(old.RootPath, newer.RootPath, [pooled.RootPath]));
        var launches = 0;
        var vm = CreateViewModel(StoppedProcessSource(), _ => launches++, preference: preference);
        await vm.InitializeAsync();

        await vm.UseProtectedVersionAsync(newer.RootPath, "6.19.0-RC3");
        Assert.AreEqual(old.RootPath, preference.ReadQueue()!.Current, "同目录但完整构建不匹配时不得互换");
        await vm.UseProtectedVersionAsync(newer.RootPath, "6.18.0-RC3");
        Assert.AreEqual(newer.RootPath, vm.PathDisplay);
        Assert.AreEqual(old.RootPath, preference.ReadQueue()!.Protected);
        await vm.UseProtectedVersionAsync(newer.RootPath, "6.18.0-RC3"); // The stale button must not switch to a different directory.
        Assert.AreEqual(newer.RootPath, preference.ReadQueue()!.Current);
        await vm.UseProtectedVersionAsync(old.RootPath, "6.18.0-RC3");
        Assert.AreEqual(old.RootPath, vm.PathDisplay);
        var check = await vm.CheckVersionsAsync();
        Assert.AreEqual(newer.RootPath, check.ProtectedPath);
        CollectionAssert.AreEqual(new[] { pooled.RootPath }, check.PoolPaths);
        Assert.AreEqual(0, launches);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ManualSwapDoesNotChangeTheQueueWhenCurrentRunsOrProtectionChanged(bool running)
    {
        using var current = new TempCubeMxFixture();
        using var backup = new TempCubeMxFixture();
        foreach (var install in new[] { current, backup }) { AddRuntimeFiles(install); EnablePatch(install); }
        var preference = new InstallationPreference(Path.Combine(current.RootPath, "queue-test.txt"));
        preference.SaveQueue(VersionQueue.Change(current.RootPath, backup.RootPath, []));
        var processes = StoppedProcessSource();
        var vm = CreateViewModel(processes, preference: preference);
        await vm.InitializeAsync();
        if (running)
            processes.Handler = () => new ProcessQueryResult(true, [new ProcessSnapshot("STM32CubeMX", current.Installation().ExecutablePath)]);
        else File.WriteAllText(PatcherPaths.AgentPath(backup.RootPath), "changed payload");
        await vm.UseProtectedVersionAsync(backup.RootPath, "6.18.0-RC3");
        Assert.AreEqual(current.RootPath, preference.ReadQueue()!.Current);
        Assert.AreEqual(backup.RootPath, preference.ReadQueue()!.Protected);
        StringAssert.Contains(vm.StatusMessage, "未切换目录");
    }

    [TestMethod]
    public async Task RepairedVersionCanReturnFromPoolToProtectionWithoutChangingCurrent()
    {
        using var current = new TempCubeMxFixture();
        using var backup = new TempCubeMxFixture();
        using var alternate = new TempCubeMxFixture();
        foreach (var install in new[] { current, backup, alternate }) { AddRuntimeFiles(install); EnablePatch(install); }
        var preference = new InstallationPreference(Path.Combine(backup.RootPath, "queue-test.txt"));
        preference.SaveQueue(VersionQueue.Change(current.RootPath, backup.RootPath, [alternate.RootPath]));
        var ini = File.ReadAllBytes(current.IniPath);
        File.Delete(current.IniPath);
        var vm = CreateViewModel(StoppedProcessSource(), preference: preference);
        await vm.InitializeAsync();
        Assert.AreEqual(backup.RootPath, preference.ReadQueue()!.Current);
        var rows = await vm.ScanVersionsAsync(null);
        Assert.IsTrue(rows.Any(row => row.PathText == current.RootPath && !row.CanSelect));
        await vm.SetProtectedVersionAsync(current.RootPath, "6.18.0-RC3");
        Assert.IsNull(preference.ReadQueue()!.Protected);

        File.WriteAllBytes(current.IniPath, ini);
        await vm.SetProtectedVersionAsync(current.RootPath, "6.18.0-RC3");
        Assert.AreEqual(current.RootPath, preference.ReadQueue()!.Protected);
        await vm.SetProtectedVersionAsync(alternate.RootPath, "6.18.0-RC3");
        var result = preference.ReadQueue()!;
        Assert.AreEqual(backup.RootPath, result.Current);
        Assert.AreEqual(alternate.RootPath, result.Protected);
        CollectionAssert.AreEqual(new[] { current.RootPath }, result.Pool);
    }

    [TestMethod]
    public async Task LaunchBadExecutableFallsBackWithoutStartingProtection()
    {
        using var current = new TempCubeMxFixture();
        using var backup = new TempCubeMxFixture();
        foreach (var install in new[] { current, backup }) { AddRuntimeFiles(install); EnablePatch(install); }
        var preference = new InstallationPreference(Path.Combine(backup.RootPath, "queue-test.txt"));
        preference.SaveQueue(VersionQueue.Change(current.RootPath, backup.RootPath, []));
        var attempts = new List<string>();
        var vm = CreateViewModel(StoppedProcessSource(), info =>
        {
            attempts.Add(info.FileName);
            throw new System.ComponentModel.Win32Exception(193);
        }, preference: preference);
        await vm.InitializeAsync();
        await vm.LaunchAsync();
        CollectionAssert.AreEqual(new[] { current.Installation().ExecutablePath }, attempts);
        Assert.AreEqual(backup.RootPath, preference.ReadQueue()!.Current);
    }

    private static void AddRuntimeFiles(TempCubeMxFixture install)
    {
        var bin = Directory.CreateDirectory(Path.Combine(install.RootPath, "jre", "bin"));
        var db = Directory.CreateDirectory(Path.Combine(install.RootPath, "db", "mcu"));
        File.WriteAllBytes(Path.Combine(bin.FullName, "javaw.exe"), [0x4D, 0x5A]);
        File.WriteAllText(Path.Combine(db.FullName, "families.xml"), "<families/>");
    }

    private static void EnableOldPayload(TempCubeMxFixture install)
    {
        EnablePatch(install);
        File.WriteAllText(PatcherPaths.AgentPath(install.RootPath), "old patch");
    }

    private static void EnablePatch(TempCubeMxFixture install)
    {
        install.WriteExpectedPayload(new FakePayloadProvider());
        File.AppendAllText(install.IniPath, PatcherPaths.AgentLine(install.RootPath) + Environment.NewLine);
    }

    private static MutableProcessSource StoppedProcessSource() => new()
    {
        Handler = () => new ProcessQueryResult(true, [])
    };

    private static MainViewModel CreateViewModel(
        IProcessSource processSource,
        Action<ProcessStartInfo>? startProcess = null,
        FakeVersionSource? versions = null,
        FakeEnvironmentSource? environment = null,
        InstallationPreference? preference = null)
    {
        var payloadProvider = new FakePayloadProvider();
        var processStateService = new ProcessStateService(processSource);
        var stateInspector = new PatchStateInspector(payloadProvider);
        var patchService = new PatchService(
            payloadProvider,
            processStateService,
            stateInspector,
            new FixedClock(new DateTimeOffset(2026, 8, 10, 0, 0, 0, TimeSpan.Zero)));
        return new MainViewModel(
            new InstallationDetector(
                environment ?? new FakeEnvironmentSource(),
                new FakeRegistrySource(),
                versions ?? new FakeVersionSource { ProductVersion = "6.18.0-RC3" },
                []),
            processStateService,
            stateInspector,
            new OperationCoordinator(patchService),
            startProcess: startProcess,
            installationPreference: preference);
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
}
