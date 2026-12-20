using System.Text.Json.Serialization;

namespace Zapor.Core.Models;

/// <summary>
/// Completed or ended lockdown session entry stored in Firestore sessionHistory.
/// </summary>
public sealed record SessionHistoryEntry
{
    [JsonPropertyName("sessionId")]
    public required string SessionId { get; init; }

    [JsonPropertyName("platform")]
    public string Platform { get; init; } = "windows";

    [JsonPropertyName("mode")]
    public SessionMode Mode { get; init; }

    [JsonPropertyName("startedAt")]
    public DateTimeOffset StartedAt { get; init; }

    [JsonPropertyName("endedAt")]
    public DateTimeOffset EndedAt { get; init; }

    [JsonPropertyName("totalFocusSeconds")]
    public double TotalFocusSeconds { get; init; }

    [JsonPropertyName("bestDeepFocusSeconds")]
    public double BestDeepFocusSeconds { get; init; }

    [JsonPropertyName("slipUpCount")]
    public int SlipUpCount { get; init; }
}

/// <summary>
/// Cross-platform Firestore document schema (Windows <-> Android).
/// Collection path convention: users/{userId}/zapor/state
/// </summary>
public sealed class SyncDocument
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("userId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("accountEmail")]
    public string? AccountEmail { get; set; }

    [JsonPropertyName("allowlist")]
    public AllowlistConfig Allowlist { get; set; } = AllowlistConfig.CreateDefault();

    [JsonPropertyName("activeLockState")]
    public ActiveLockState ActiveLockState { get; set; } = new();

    [JsonPropertyName("deepFocusRecord")]
    public double DeepFocusRecordSeconds { get; set; }

    [JsonPropertyName("sessionHistory")]
    public List<SessionHistoryEntry> SessionHistory { get; set; } = [];

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
