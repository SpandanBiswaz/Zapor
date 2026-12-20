using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Handles enforcement when a non-allowed process or window state violation is detected.
/// </summary>
public interface IAppBlocker
{
    Task BlockProcessAsync(
        int processId,
        string processName,
        BlockReason reason,
        CancellationToken cancellationToken = default);
}
