using System.Text.Json.Serialization;

namespace Zapor.Core.Models;

/// <summary>
/// Persisted local configuration and focus records stored at %AppData%\Zapor\config.json.
/// </summary>
public sealed class ZaporConfig
{
    [JsonPropertyName("allowlist")]
    public AllowlistConfig Allowlist { get; set; } = AllowlistConfig.CreateDefault();

    [JsonPropertyName("enforceFullscreenOnLockedWindow")]
    public bool EnforceFullscreenOnLockedWindow { get; set; }

    [JsonPropertyName("lastMode")]
    public SessionMode LastMode { get; set; } = SessionMode.CustomTimer;

    [JsonPropertyName("lastCustomMinutes")]
    public int LastCustomMinutes { get; set; } = 60;

    [JsonPropertyName("records")]
    public ZaporRecords Records { get; set; } = new();

    public static ZaporConfig CreateDefault() => new()
    {
        Allowlist = AllowlistConfig.CreateDefault(),
        EnforceFullscreenOnLockedWindow = false,
        LastMode = SessionMode.CustomTimer,
        LastCustomMinutes = 60,
        Records = new ZaporRecords()
    };
}

/// <summary>
/// Lightweight local focus records persisted with ZaporConfig.
/// </summary>
public sealed class ZaporRecords
{
    [JsonPropertyName("bestDeepFocusSeconds")]
    public double BestDeepFocusSeconds { get; set; }

    [JsonPropertyName("totalFocusSeconds")]
    public double TotalFocusSeconds { get; set; }

    [JsonPropertyName("completedSessions")]
    public int CompletedSessions { get; set; }

    [JsonPropertyName("totalSlipUps")]
    public int TotalSlipUps { get; set; }

    [JsonPropertyName("lastSessionAt")]
    public DateTimeOffset? LastSessionAt { get; set; }
}

/// <summary>
/// JSON message envelope exchanged over the ZaporLockPipe named pipe.
/// </summary>
public sealed class ZaporIpcMessage
{
    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    [JsonPropertyName("reason")]
    public BlockReason? Reason { get; init; }

    [JsonPropertyName("target")]
    public string? Target { get; init; }

    [JsonPropertyName("timestamp")]
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    [JsonPropertyName("lockState")]
    public ActiveLockState? LockState { get; init; }
}

public static class ZaporIpcMessageTypes
{
    public const string Blocked = "blocked";
    public const string GetLockState = "get_lock_state";
    public const string LockStateResponse = "lock_state";
    public const string Ping = "ping";
}
