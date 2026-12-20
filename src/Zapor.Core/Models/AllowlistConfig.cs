using System.Text.Json.Serialization;

namespace Zapor.Core.Models;

/// <summary>
/// Represents a single allowed desktop application entry on the default-deny allowlist.
/// </summary>
public sealed record AllowedAppEntry
{
    [JsonPropertyName("displayName")]
    public required string DisplayName { get; init; }

    [JsonPropertyName("processName")]
    public required string ProcessName { get; init; }

    [JsonPropertyName("executablePath")]
    public string? ExecutablePath { get; init; }
}

/// <summary>
/// Allowlist-first ("default deny") configuration.
/// Everything not listed here is blocked while a lockdown session is active.
/// </summary>
public sealed class AllowlistConfig
{
    [JsonPropertyName("allowedApps")]
    public List<AllowedAppEntry> AllowedApps { get; init; } = [];

    [JsonPropertyName("allowedDomains")]
    public List<string> AllowedDomains { get; init; } = [];

    public static AllowlistConfig CreateDefault() => new()
    {
        AllowedApps =
        [
            new AllowedAppEntry { DisplayName = "Kazhdyy", ProcessName = "Kazhdyy" },
            new AllowedAppEntry { DisplayName = "PDF Reader", ProcessName = "SumatraPDF" },
            new AllowedAppEntry { DisplayName = "VS Code", ProcessName = "Code" }
        ],
        AllowedDomains =
        [
            "ncert.nic.in",
            "github.com",
            "khanacademy.org",
            "zapor.pages.dev"
        ]
    };

    public AllowlistConfig Clone() => new()
    {
        AllowedApps = [.. AllowedApps],
        AllowedDomains = [.. AllowedDomains]
    };
}
