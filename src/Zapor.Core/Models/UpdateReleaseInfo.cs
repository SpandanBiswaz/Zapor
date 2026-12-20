namespace Zapor.Core.Models;

/// <summary>
/// Metadata returned when checking GitHub Releases for anti-bypass patches.
/// </summary>
public sealed record UpdateReleaseInfo(
    string TagName,
    Version Version,
    string ReleaseUrl,
    string? AssetDownloadUrl,
    string? ExpectedSha256,
    string? ReleaseNotes,
    DateTimeOffset PublishedAt);
