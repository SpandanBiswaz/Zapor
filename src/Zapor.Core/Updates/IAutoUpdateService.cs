using Zapor.Core.Models;

namespace Zapor.Core.Updates;

/// <summary>
/// Background updater contract targeting GitHub Releases so anti-bypass patches
/// can be pushed automatically on launch.
/// </summary>
public interface IAutoUpdateService
{
    string RepositorySlug { get; }

    Task<UpdateReleaseInfo?> CheckForUpdateAsync(
        Version currentVersion,
        CancellationToken cancellationToken = default);
}
