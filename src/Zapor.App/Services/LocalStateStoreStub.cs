using System.IO;
using System.Text.Json;
using Zapor.Core.Models;

namespace Zapor.App.Services;

/// <summary>
/// Placeholder local persistence store for AllowlistConfig and ActiveLockState.
/// </summary>
public sealed class LocalStateStoreStub
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public string StateFilePath { get; } =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zapor",
            "state.json");

    public Task<AllowlistConfig> LoadAllowlistAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(AllowlistConfig.CreateDefault());
    }

    public Task SaveAllowlistAsync(AllowlistConfig allowlist, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowlist);
        cancellationToken.ThrowIfCancellationRequested();
        _ = JsonSerializer.Serialize(allowlist, JsonOptions);
        // TODO: Write atomically to StateFilePath with tamper-detection hash.
        return Task.CompletedTask;
    }
}
