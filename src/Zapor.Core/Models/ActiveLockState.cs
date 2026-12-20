using System.Text.Json.Serialization;

namespace Zapor.Core.Models;

/// <summary>
/// Serializable active lock state shared between Zapor.App, Zapor.Watcher,
/// and cross-platform Firestore sync.
/// </summary>
public sealed class ActiveLockState
{
    [JsonPropertyName("sessionStart")]
    public DateTimeOffset? SessionStart { get; set; }

    [JsonPropertyName("deepFocusStart")]
    public DateTimeOffset? DeepFocusStart { get; set; }

    [JsonPropertyName("mode")]
    public SessionMode Mode { get; set; } = SessionMode.CustomTimer;

    /// <summary>
    /// Target countdown duration in seconds (used when Mode == CustomTimer).
    /// </summary>
    [JsonPropertyName("duration")]
    public double DurationSeconds { get; set; } = 3600;

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("slipUpCount")]
    public int SlipUpCount { get; set; }
}
