using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Named-pipe IPC contract connecting the background Zapor.Watcher Windows Service
/// to Zapor.App so the fullscreen BLOCKED! overlay triggers immediately.
/// </summary>
public interface IIpcNotifier
{
    Task NotifyBlockedAsync(
        BlockReason reason,
        string target,
        CancellationToken cancellationToken = default);

    Task<ActiveLockState?> RequestCurrentLockStateAsync(
        CancellationToken cancellationToken = default);
}
