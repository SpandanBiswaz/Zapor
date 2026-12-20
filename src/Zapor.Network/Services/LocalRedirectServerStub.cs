using Zapor.Core.Interop;
using Zapor.Network.Contracts;
using Zapor.Network.Models;

namespace Zapor.Network.Services;

/// <summary>
/// Loopback 127.0.0.1 redirect server skeleton.
/// Issues HTTP 302 redirects to https://zapor.pages.dev/blocked?site=&lt;domain&gt;&amp;deep_reset=1
/// and falls back to Fallback/blocked-offline.html when offline.
/// </summary>
public sealed class LocalRedirectServerStub : ILocalRedirectServer
{
    private readonly NetworkFilterConfig _config;

    public LocalRedirectServerStub(NetworkFilterConfig? config = null)
    {
        _config = config ?? new NetworkFilterConfig();
    }

    public bool IsRunning { get; private set; }

    public NetworkFilterConfig Config => _config;

    public event EventHandler<string>? DomainBlocked;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // TODO (Phase 1 implementation):
        //   Bind HttpListener or Kestrel minimal server strictly to http://127.0.0.1:{_config.RedirectPort}
        //   For each intercepted request:
        //     1. Extract host/domain from query or Host header.
        //     2. Raise DomainBlocked event so SessionStateMachine resets Deep Focus Time to 00:00.
        //     3. If online and PreferOnlineRedirect == true -> return 302 with Location = BuildRedirectLocation(domain).
        //     4. Otherwise -> serve _config.OfflineFallbackAssetPath (HTTP 403, text/html).
        IsRunning = true;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IsRunning = false;
        return Task.CompletedTask;
    }

    public string BuildRedirectLocation(string blockedDomain, bool deepReset = true)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_config.RedirectBaseUrl)
            ? ZaporConstants.BlockedRedirectBaseUrl
            : _config.RedirectBaseUrl.TrimEnd('/');

        var safeDomain = Uri.EscapeDataString(string.IsNullOrWhiteSpace(blockedDomain) ? "unknown" : blockedDomain.Trim());
        var resetFlag = deepReset ? "1" : "0";
        return $"{baseUrl}?site={safeDomain}&deep_reset={resetFlag}";
    }

    internal void RaiseDomainBlockedForTesting(string domain) =>
        DomainBlocked?.Invoke(this, domain);
}
