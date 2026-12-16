using System.Security.Principal;

namespace STM32CubeMX.ChinesePatcher.Services;

internal sealed class LauncherInstance(Mutex mutex) : IDisposable
{
    internal const string UpdateHandoff = "--after-update";
    private bool _ownsMutex;

    internal static LauncherInstance ForCurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new LauncherInstance(new Mutex(false, $@"Local\STM32CubeMX-Chinese-Patcher.UI.{identity.User!.Value}"));
    }

    // Acquire and release on the WPF dispatcher thread. Elevated workers do not take this lock.
    internal bool TryAcquire()
    {
        if (_ownsMutex) return true;
        try { _ownsMutex = mutex.WaitOne(0); }
        catch (AbandonedMutexException) { _ownsMutex = true; }
        return _ownsMutex;
    }

    public void Dispose()
    {
        if (_ownsMutex) mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
