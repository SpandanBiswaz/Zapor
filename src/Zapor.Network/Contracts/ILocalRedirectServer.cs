namespace Zapor.Network.Contracts;

/// <summary>
/// Local HTTP server bound exclusively to 127.0.0.1 that issues:
///   - HTTP 302 redirect -> https://zapor.pages.dev/blocked?site=&lt;domain&gt;&amp;deep_reset=1
///   - Offline dark-slate fallback HTML when internet access is unavailable
/// </summary>
public interface ILocalRedirectServer
{
    bool IsRunning { get; }

    event EventHandler<string>? DomainBlocked;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    string BuildRedirectLocation(string blockedDomain, bool deepReset = true);
}
