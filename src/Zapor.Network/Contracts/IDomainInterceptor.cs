using Zapor.Core.Models;

namespace Zapor.Network.Contracts;

/// <summary>
/// Default-deny domain matcher deciding whether a host is permitted during lockdown.
/// </summary>
public interface IDomainInterceptor
{
    bool IsDomainAllowed(string hostOrUrl, AllowlistConfig allowlist);

    string NormalizeHost(string hostOrUrl);
}
