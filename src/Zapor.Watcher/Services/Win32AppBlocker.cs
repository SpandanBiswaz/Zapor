using Microsoft.Extensions.Logging;
using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Non-destructive enforcement handler: reports the violation via ZaporLockPipe IPC
/// so Zapor.App immediately displays the fullscreen BLOCKED! overlay and resets Deep Focus.
/// </summary>
public sealed class Win32AppBlocker : IAppBlocker
{
    private readonly IIpcNotifier _ipcNotifier;
    private readonly ILogger<Win32AppBlocker>? _logger;

    public Win32AppBlocker(IIpcNotifier ipcNotifier, ILogger<Win32AppBlocker>? logger = null)
    {
        _ipcNotifier = ipcNotifier ?? throw new ArgumentNullException(nameof(ipcNotifier));
        _logger = logger;
    }

    public async Task BlockProcessAsync(
        int processId,
        string processName,
        BlockReason reason,
        CancellationToken cancellationToken = default)
    {
        _logger?.LogWarning(
            "Blocked distraction: {ProcessName} (PID {Pid}) — Reason: {Reason}",
            processName,
            processId,
            reason);

        await _ipcNotifier.NotifyBlockedAsync(reason, processName, cancellationToken).ConfigureAwait(false);
    }
}
