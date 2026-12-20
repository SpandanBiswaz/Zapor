using Zapor.Core.Models;

namespace Zapor.Core.Sync;

/// <summary>
/// Cross-platform Firebase Firestore synchronization contract (Windows <-> Android).
/// </summary>
public interface IFirebaseSyncService
{
    bool IsConfigured { get; }

    Task<SyncDocument?> PullStateAsync(string userId, CancellationToken cancellationToken = default);

    Task PushStateAsync(SyncDocument document, CancellationToken cancellationToken = default);

    Task PushActiveLockStateAsync(
        string userId,
        ActiveLockState lockState,
        CancellationToken cancellationToken = default);

    Task AppendSessionHistoryAsync(
        string userId,
        SessionHistoryEntry entry,
        CancellationToken cancellationToken = default);
}
