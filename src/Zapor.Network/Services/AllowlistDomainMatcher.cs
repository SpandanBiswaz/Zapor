using Zapor.Core.Models;
using Zapor.Network.Contracts;

namespace Zapor.Network.Services;

/// <summary>
/// Pure default-deny allowlist matcher.
/// Permits exact matches and strict subdomains (e.g., github.com allows docs.github.com,
/// while blocking notgithub.com).
/// </summary>
public sealed class AllowlistDomainMatcher : IDomainInterceptor
{
    public bool IsDomainAllowed(string hostOrUrl, AllowlistConfig allowlist)
    {
        ArgumentNullException.ThrowIfNull(allowlist);

        var candidate = NormalizeHost(hostOrUrl);
        if (string.IsNullOrEmpty(candidate))
        {
            return false;
        }

        // Loopback traffic is always allowed so the local redirect/fallback server stays reachable.
        if (candidate is "127.0.0.1" or "localhost" or "::1")
        {
            return true;
        }

        foreach (var rawAllowed in allowlist.AllowedDomains)
        {
            var allowed = NormalizeHost(rawAllowed);
            if (string.IsNullOrEmpty(allowed))
            {
                continue;
            }

            if (candidate.Equals(allowed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (candidate.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public string NormalizeHost(string hostOrUrl)
    {
        if (string.IsNullOrWhiteSpace(hostOrUrl))
        {
            return string.Empty;
        }

        var trimmed = hostOrUrl.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absoluteUri))
        {
            return absoluteUri.Host.TrimEnd('.').ToLowerInvariant();
        }

        if (Uri.TryCreate($"https://{trimmed}", UriKind.Absolute, out var parsedUri))
        {
            return parsedUri.Host.TrimEnd('.').ToLowerInvariant();
        }

        return trimmed.Split('/')[0].Split(':')[0].TrimEnd('.').ToLowerInvariant();
    }
}
