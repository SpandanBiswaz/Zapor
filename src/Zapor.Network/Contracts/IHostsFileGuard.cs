using Zapor.Core.Models;

namespace Zapor.Network.Contracts;

/// <summary>
/// Contract for safely snapshotting, applying, and restoring the Windows hosts file
/// (or DNS/WFP policy) to route non-allowed domains to 127.0.0.1 across all browsers.
/// </summary>
public interface IHostsFileGuard
{
    string HostsFilePath { get; }

    Task BackupAsync(string backupPath, CancellationToken cancellationToken = default);

    Task ApplyLockdownPolicyAsync(AllowlistConfig allowlist, CancellationToken cancellationToken = default);

    Task RestoreAsync(string backupPath, CancellationToken cancellationToken = default);
}
