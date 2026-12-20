namespace Winhance.Core.Features.Common.Interfaces;

public interface IWindowsUIManagementService
{
    bool IsProcessRunning(string processName);
    void KillProcess(string processName);

    // Process.Kill only requests termination; waits until processes actually exit.
    bool KillProcessAndWait(string processName, int timeoutMs);
    // Graceful Ctrl+Shift taskbar exit so Explorer saves state; false means fall back to KillProcessAndWait.
    bool TryGracefulShellExit(int timeoutMs);
    // Window probe (fails closed) rather than process probe.
    bool IsShellWindowAlive();
    // True once TrayNotifyWnd/ReBarWindow32 exist; Win10 crashes if ImmersiveColorSet fires earlier.
    bool IsShellReady();
    // Non-blocking NULL-lParam WM_SETTINGCHANGE for non-appearance settings.
    void BroadcastShellRefresh();
    // Synchronous per-window ImmersiveColorSet/theme broadcast; use only for WindowsChange.Appearance.
    void BroadcastThemeRefresh();

    void BroadcastAccessibilitySettingChange();

    void BroadcastRegionalSettingChange();

    // Tells Explorer to re-read the environment, so a program started from it sees a new PATH entry.
    void BroadcastEnvironmentChange();

    // Presses Num Lock when its live state differs from the user's saved InitialKeyboardIndicators (WindowsChange.NumLock).
    void MatchNumLockToSavedValue();
}
