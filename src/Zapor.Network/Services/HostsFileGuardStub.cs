using Zapor.Core.Models;
using Zapor.Network.Contracts;

namespace Zapor.Network.Services;

/// <summary>
/// Skeleton guard for transactional hosts-file / local DNS redirection.
/// Never touches the live Windows hosts file in the v1.0 base scaffold.
/// </summary>
public sealed class HostsFileGuardStub : IHostsFileGuard
{
    public const string BlockStartMarker = "# >>> ZAPOR LOCKDOWN START";
    public const string BlockEndMarker = "# <<< ZAPOR LOCKDOWN END";

    public string HostsFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "drivers",
            "etc",
            "hosts");

    public Task BackupAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Copy HostsFilePath to a tamper-protected backup path before applying rules.
        return Task.CompletedTask;
    }

    public Task ApplyLockdownPolicyAsync(AllowlistConfig allowlist, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowlist);
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Pair with WFP / local DNS proxy on 127.0.0.1 for true default-deny
        //       across all browsers including Incognito/InPrivate and DoH.
        return Task.CompletedTask;
    }

    public Task RestoreAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // TODO: Strip BlockStartMarker..BlockEndMarker or restore verified backup snapshot.
        return Task.CompletedTask;
    }
}
