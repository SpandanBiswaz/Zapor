using System.Text.Json;
using Zapor.Core.Models;

namespace Zapor.Core.Sync;

/// <summary>
/// Base-scaffold stub implementing the Firestore SyncDocument JSON contract locally.
/// Replace internals with Firebase Auth + Firestore REST/SDK client when credentials are wired.
/// </summary>
public sealed class FirebaseSyncStub : IFirebaseSyncService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private string? _lastSerializedDocument;

    public bool IsConfigured => false;

    public string? LastSerializedDocument => _lastSerializedDocument;

    public Task<SyncDocument?> PullStateAsync(string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(_lastSerializedDocument))
        {
            return Task.FromResult<SyncDocument?>(null);
        }

        var doc = JsonSerializer.Deserialize<SyncDocument>(_lastSerializedDocument, JsonOptions);
        return Task.FromResult(doc);
    }

    public Task PushStateAsync(SyncDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();

        document.UpdatedAt = DateTimeOffset.UtcNow;
        _lastSerializedDocument = JsonSerializer.Serialize(document, JsonOptions);
        return Task.CompletedTask;
    }

    public Task PushActiveLockStateAsync(
        string userId,
        ActiveLockState lockState,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: PATCH users/{userId}/zapor/state -> activeLockState field in Firestore.
        return Task.CompletedTask;
    }

    public Task AppendSessionHistoryAsync(
        string userId,
        SessionHistoryEntry entry,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: ArrayUnion sessionHistory entry in Firestore document.
        return Task.CompletedTask;
    }
}
