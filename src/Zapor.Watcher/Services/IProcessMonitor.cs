namespace Zapor.Watcher.Services;

/// <summary>
/// Snapshot of the currently active desktop foreground window.
/// </summary>
public sealed record ForegroundWindowSnapshot(
    int ProcessId,
    string ProcessName,
    string WindowTitle,
    bool IsMinimized,
    bool IsFullscreen);

/// <summary>
/// Monitors foreground windows and running processes against the active Zapor allowlist.
/// </summary>
public interface IProcessMonitor
{
    ForegroundWindowSnapshot? GetForegroundWindow();

    IReadOnlyList<string> GetRunningProcessNames();
}
