using System.IO;
using System.Text;
using System.Text.Json;
using Zapor.Core.Models;

namespace Zapor.App.Services;

/// <summary>
/// Atomic local JSON persistence store at %AppData%\Zapor\config.json.
/// Persists Allowlist (apps + domains), fullscreen enforcement toggle, last mode/duration,
/// and focus records.
/// </summary>
public sealed class LocalStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _writeLock = new();

    public string ConfigDirectory { get; } =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Zapor");

    public string ConfigFilePath => Path.Combine(ConfigDirectory, "config.json");

    public ZaporConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
            {
                var defaults = ZaporConfig.CreateDefault();
                Save(defaults);
                return defaults;
            }

            var json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
            var loaded = JsonSerializer.Deserialize<ZaporConfig>(json, JsonOptions);
            if (loaded is null)
            {
                return ZaporConfig.CreateDefault();
            }

            loaded.Allowlist ??= AllowlistConfig.CreateDefault();
            loaded.Records ??= new ZaporRecords();
            loaded.LastCustomMinutes = Math.Clamp(loaded.LastCustomMinutes, 1, 720);
            return loaded;
        }
        catch
        {
            return ZaporConfig.CreateDefault();
        }
    }

    public void Save(ZaporConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        lock (_writeLock)
        {
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                var json = JsonSerializer.Serialize(config, JsonOptions);
                var tempPath = ConfigFilePath + ".tmp";
                File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                File.Move(tempPath, ConfigFilePath, overwrite: true);
            }
            catch
            {
                // Avoid crashing the UI if disk write is momentarily denied.
            }
        }
    }
}
