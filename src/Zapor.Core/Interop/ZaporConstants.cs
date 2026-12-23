namespace Zapor.Core.Interop;

/// <summary>
/// Shared constants across Zapor.Core, Zapor.Watcher, Zapor.Network, and Zapor.App.
/// </summary>
public static class ZaporConstants
{
    public const string ProductName = "Zapor";
    public const string ProductDisplayName = "ZAPOR";
    public const string IpcPipeName = "Zapor.Watcher.Ipc.v1";
    public const string ServiceName = "ZaporWatcherService";

    public const string LoopbackHost = "127.0.0.1";
    public const int DefaultRedirectPort = 47891;
    public const string BlockedRedirectBaseUrl = "https://zapor.pages.dev/blocked";

    // Kazhdyy dark-slate palette tokens (purple accent)
    public const string ColorBackground = "#111318";
    public const string ColorSurface = "#14171D";
    public const string ColorSurfaceElevated = "#1C2029";
    public const string ColorBorderSubtle = "#262B36";
    public const string ColorAccent = "#8B5CF6";
    public const string ColorAccentHover = "#A78BFA";
    public const string ColorAccentTint = "rgba(139, 92, 246, 0.14)";

    public static string BuildBlockedRedirectUrl(string domain, bool deepReset = true)
    {
        var safeDomain = Uri.EscapeDataString(string.IsNullOrWhiteSpace(domain) ? "unknown" : domain.Trim());
        var resetFlag = deepReset ? "1" : "0";
        return $"{BlockedRedirectBaseUrl}?site={safeDomain}&deep_reset={resetFlag}";
    }
}
