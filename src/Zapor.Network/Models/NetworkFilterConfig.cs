using Zapor.Core.Interop;

namespace Zapor.Network.Models;

/// <summary>
/// Configuration for the local loopback (127.0.0.1) domain interceptor and redirect server.
/// Intercepts non-allowed domains across all browsers (including Incognito/InPrivate)
/// and issues an HTTP 302 redirect to zapor.pages.dev/blocked with an offline fallback.
/// </summary>
public sealed class NetworkFilterConfig
{
    public string LoopbackAddress { get; init; } = ZaporConstants.LoopbackHost;

    public int RedirectPort { get; init; } = ZaporConstants.DefaultRedirectPort;

    public string RedirectBaseUrl { get; init; } = ZaporConstants.BlockedRedirectBaseUrl;

    public string OfflineFallbackAssetPath { get; init; } = "Fallback/blocked-offline.html";

    public bool EnableHostsFileGuard { get; init; } = true;

    public bool PreferOnlineRedirect { get; init; } = true;
}
