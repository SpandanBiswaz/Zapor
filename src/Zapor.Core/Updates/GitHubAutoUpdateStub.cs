using Zapor.Core.Models;

namespace Zapor.Core.Updates;

/// <summary>
/// Skeleton GitHub Releases update checker invoked silently on application startup.
/// Network calls and signature verification are intentionally stubbed in the v1.0 base scaffold.
/// </summary>
public sealed class GitHubAutoUpdateStub : IAutoUpdateService
{
    public GitHubAutoUpdateStub(string repositorySlug = "OWNER/zapor")
    {
        RepositorySlug = repositorySlug;
    }

    public string RepositorySlug { get; }

    public string ReleasesEndpoint =>
        $"https://api.github.com/repos/{RepositorySlug}/releases/latest";

    public Task<UpdateReleaseInfo?> CheckForUpdateAsync(
        Version currentVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(currentVersion);
        cancellationToken.ThrowIfCancellationRequested();

        // TODO: Query ReleasesEndpoint with User-Agent header, compare semantic tags,
        //       verify SHA-256 + Authenticode signature before staging any installer.
        return Task.FromResult<UpdateReleaseInfo?>(null);
    }
}
