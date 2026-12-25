using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Zapor.Core.Interop;
using Zapor.Network.Contracts;
using Zapor.Network.Models;

namespace Zapor.Network.Services;

/// <summary>
/// Loopback HTTP server bound exclusively to 127.0.0.1:47891 (via TcpListener so no
/// HTTP.SYS URLACL / admin rights are required and arbitrary intercepted Host headers work).
///   - Issues HTTP 302 redirect -> https://zapor.pages.dev/blocked?site=&lt;domain&gt;&amp;deep_reset=1
///   - Falls back automatically to Fallback/blocked-offline.html when offline.
///   - Enforces a 2-second per-domain cooldown before re-raising DomainBlocked.
/// </summary>
public sealed class LocalRedirectServer : ILocalRedirectServer, IDisposable
{
    private static readonly TimeSpan DomainCooldown = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ConnectivityCacheDuration = TimeSpan.FromSeconds(10);

    private readonly NetworkFilterConfig _config;
    private readonly AllowlistDomainMatcher _domainMatcher = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastBlockedByDomain = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoopTask;
    private string? _cachedOfflineHtml;
    private bool _lastKnownOnline = true;
    private DateTimeOffset _lastConnectivityCheck = DateTimeOffset.MinValue;
    private bool _disposed;

    public LocalRedirectServer(NetworkFilterConfig? config = null)
    {
        _config = config ?? new NetworkFilterConfig();
    }

    public bool IsRunning { get; private set; }

    public NetworkFilterConfig Config => _config;

    public event EventHandler<string>? DomainBlocked;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsRunning)
            {
                return;
            }

            if (!IPAddress.TryParse(_config.LoopbackAddress, out var address))
            {
                address = IPAddress.Loopback;
            }

            var listener = new TcpListener(address, _config.RedirectPort);
            listener.Start(backlog: 64);

            _listener = listener;
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            IsRunning = true;
            _acceptLoopTask = Task.Run(() => AcceptLoopAsync(listener, _cts.Token), CancellationToken.None);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsRunning && _listener is null)
            {
                return;
            }

            IsRunning = false;
            try
            {
                _cts?.Cancel();
            }
            catch
            {
                // Ignore cancellation errors during teardown.
            }

            try
            {
                _listener?.Stop();
            }
            catch
            {
                // Ignore socket close errors during teardown.
            }

            if (_acceptLoopTask is not null)
            {
                try
                {
                    await _acceptLoopTask.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    // Best-effort drain.
                }
            }

            _acceptLoopTask = null;
            _cts?.Dispose();
            _cts = null;
            _listener = null;
        }
        finally
        {
            _lifecycleLock.Release();
        }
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

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
                continue;
            }

            _ = Task.Run(() => HandleClientAsync(client, cancellationToken), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            client.ReceiveTimeout = 2000;
            client.SendTimeout = 2000;

            try
            {
                using var stream = client.GetStream();
                var buffer = new byte[4096];
                var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                {
                    return;
                }

                var requestText = Encoding.ASCII.GetString(buffer, 0, read);
                var lines = requestText.Split(["\r\n", "\n"], StringSplitOptions.None);
                if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
                {
                    return;
                }

                var requestParts = lines[0].Split(' ');
                var rawTarget = requestParts.Length >= 2 ? requestParts[1] : "/";

                string? hostHeader = null;
                for (var i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrEmpty(lines[i]))
                    {
                        break;
                    }

                    if (lines[i].StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
                    {
                        hostHeader = lines[i][5..].Trim();
                        break;
                    }
                }

                var pathOnly = rawTarget.Split('?')[0];
                if (pathOnly.Equals("/health", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteResponseAsync(
                        stream,
                        "200 OK",
                        "text/plain; charset=utf-8",
                        Encoding.UTF8.GetBytes("ZAPOR OK"),
                        extraHeaders: null,
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (pathOnly.Equals("/favicon.ico", StringComparison.OrdinalIgnoreCase))
                {
                    await WriteResponseAsync(
                        stream,
                        "204 No Content",
                        "image/x-icon",
                        [],
                        extraHeaders: null,
                        cancellationToken).ConfigureAwait(false);
                    return;
                }

                var domain = ResolveBlockedDomain(rawTarget, hostHeader);
                if (!IsLoopbackOnly(domain) && ShouldNotifyDomain(domain))
                {
                    DomainBlocked?.Invoke(this, domain);
                }

                var useOnlineRedirect = _config.PreferOnlineRedirect && IsLikelyOnline();
                if (useOnlineRedirect)
                {
                    var location = BuildRedirectLocation(domain, deepReset: true);
                    var body = Encoding.UTF8.GetBytes($"Redirecting to {location}");
                    await WriteResponseAsync(
                        stream,
                        "302 Found",
                        "text/plain; charset=utf-8",
                        body,
                        $"Location: {location}\r\nCache-Control: no-store\r\n",
                        cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    var html = LoadOfflineFallbackHtml(domain);
                    await WriteResponseAsync(
                        stream,
                        "403 Forbidden",
                        "text/html; charset=utf-8",
                        Encoding.UTF8.GetBytes(html),
                        "Cache-Control: no-store\r\n",
                        cancellationToken).ConfigureAwait(false);
                }
            }
            catch
            {
                // Never crash the loopback redirector on aborted browser sockets.
            }
        }
    }

    private string ResolveBlockedDomain(string rawTarget, string? hostHeader)
    {
        var queryIndex = rawTarget.IndexOf('?');
        if (queryIndex >= 0 && queryIndex + 1 < rawTarget.Length)
        {
            var query = rawTarget[(queryIndex + 1)..];
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                var key = Uri.UnescapeDataString(pair[..eq]);
                if (key.Equals("site", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("domain", StringComparison.OrdinalIgnoreCase))
                {
                    var value = Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
                    var normalized = _domainMatcher.NormalizeHost(value);
                    if (!string.IsNullOrWhiteSpace(normalized))
                    {
                        return normalized;
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(hostHeader))
        {
            var normalizedHost = _domainMatcher.NormalizeHost(hostHeader);
            if (!string.IsNullOrWhiteSpace(normalizedHost))
            {
                return normalizedHost;
            }
        }

        return "unknown";
    }

    private static bool IsLoopbackOnly(string domain) =>
        string.IsNullOrWhiteSpace(domain)
        || domain.Equals("unknown", StringComparison.OrdinalIgnoreCase)
        || domain.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
        || domain.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || domain.Equals("::1", StringComparison.OrdinalIgnoreCase);

    private bool ShouldNotifyDomain(string domain)
    {
        var now = DateTimeOffset.UtcNow;
        if (_lastBlockedByDomain.TryGetValue(domain, out var previous) && (now - previous) < DomainCooldown)
        {
            return false;
        }

        _lastBlockedByDomain[domain] = now;
        return true;
    }

    private bool IsLikelyOnline()
    {
        var now = DateTimeOffset.UtcNow;
        if ((now - _lastConnectivityCheck) < ConnectivityCacheDuration)
        {
            return _lastKnownOnline;
        }

        _lastConnectivityCheck = now;
        try
        {
            _lastKnownOnline = NetworkInterface.GetIsNetworkAvailable();
            if (_lastKnownOnline)
            {
                // Confirm we have at least one non-loopback Up interface.
                _lastKnownOnline = NetworkInterface.GetAllNetworkInterfaces().Any(nic =>
                    nic.OperationalStatus == OperationalStatus.Up
                    && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    && nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel);
            }
        }
        catch
        {
            _lastKnownOnline = false;
        }

        return _lastKnownOnline;
    }

    private string LoadOfflineFallbackHtml(string blockedDomain)
    {
        if (_cachedOfflineHtml is null)
        {
            var diskPath = Path.Combine(AppContext.BaseDirectory, _config.OfflineFallbackAssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(diskPath))
            {
                _cachedOfflineHtml = File.ReadAllText(diskPath, Encoding.UTF8);
            }
            else
            {
                var asm = typeof(LocalRedirectServer).GetTypeInfo().Assembly;
                using var stream = asm.GetManifestResourceStream("Zapor.Network.Fallback.blocked-offline.html");
                if (stream is not null)
                {
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    _cachedOfflineHtml = reader.ReadToEnd();
                }
                else
                {
                    _cachedOfflineHtml =
                        "<!doctype html><html><body style=\"background:#111318;color:#f3f4f6;font-family:sans-serif;text-align:center;padding:80px\">" +
                        "<h1>BLOCKED!</h1><p style=\"color:#a78bfa\">Spandan thinks it's bad to be distracted</p>" +
                        "<p>Deep Focus Timer reset to 00:00</p></body></html>";
                }
            }
        }

        var safeDomain = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(blockedDomain) ? "unknown" : blockedDomain);
        return _cachedOfflineHtml.Replace("Blocked: unknown", $"Blocked: {safeDomain}");
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        string status,
        string contentType,
        byte[] body,
        string? extraHeaders,
        CancellationToken cancellationToken)
    {
        var headerBuilder = new StringBuilder();
        headerBuilder.Append($"HTTP/1.1 {status}\r\n");
        headerBuilder.Append($"Content-Type: {contentType}\r\n");
        headerBuilder.Append($"Content-Length: {body.Length}\r\n");
        if (!string.IsNullOrEmpty(extraHeaders))
        {
            headerBuilder.Append(extraHeaders);
        }

        headerBuilder.Append("Connection: close\r\n\r\n");

        var headerBytes = Encoding.ASCII.GetBytes(headerBuilder.ToString());
        await stream.WriteAsync(headerBytes, cancellationToken).ConfigureAwait(false);
        if (body.Length > 0)
        {
            await stream.WriteAsync(body, cancellationToken).ConfigureAwait(false);
        }

        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _cts?.Cancel();
            _listener?.Stop();
        }
        catch
        {
            // Ignore disposal errors.
        }

        _cts?.Dispose();
        _lifecycleLock.Dispose();
    }
}
