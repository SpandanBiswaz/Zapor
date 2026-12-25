namespace Zapor.Watcher.Services;

/// <summary>
/// Snapshot of the currently active desktop foreground window.
/// </summary>
public sealed record ForegroundWindowSnapshot(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    bool IsMinimized,
    bool IsFullscreen,
    nint WindowHandle = 0,
    string? ExecutablePath = null,
    bool IsVisible = true,
    bool IsMaximized = false);

/// <summary>
/// Monitors foreground windows and running processes against the active Zapor allowlist.
/// </summary>
public interface IProcessMonitor
{
    ForegroundWindowSnapshot? GetForegroundWindow();

    IReadOnlyList<string> GetRunningProcessNames();

    bool IsWindowMinimized(nint windowHandle);

    bool IsWindowValid(nint windowHandle);

    bool IsWindowFullscreenOrMaximized(nint windowHandle);

    bool TryFocusWindow(nint windowHandle);
}
