using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using Zapor.Core.Interop;
using Zapor.Core.Models;

namespace Zapor.Network.Services;

/// <summary>
/// Serializable snapshot of pre-lockdown Chromium browser policies so they can be
/// restored atomically on session end, app exit, or startup crash recovery.
/// </summary>
public sealed class BrowserPolicyBackup
{
    public string Hive { get; set; } = "HKCU";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<BrowserPolicyKeyBackup> Keys { get; set; } = [];
}

public sealed class BrowserPolicyKeyBackup
{
    public string SubKeyPath { get; set; } = string.Empty;
    public bool BlocklistKeyExisted { get; set; }
    public Dictionary<string, string> BlocklistValues { get; set; } = [];
    public bool AllowlistKeyExisted { get; set; }
    public Dictionary<string, string> AllowlistValues { get; set; } = [];
}

public sealed record BrowserPolicyApplyResult(
    bool Applied,
    string HiveName,
    int BrowserCount,
    int AllowedPatternCount,
    string StatusMessage);

/// <summary>
/// Enforces true default-deny website blocking across Google Chrome, Microsoft Edge, and Brave
/// via Chromium Enterprise Registry Policies:
///   - URLBlocklist = ["*"] (blocks ALL websites by default, even when the browser app is allowed)
///   - URLAllowlist = user's allowed domains + zapor.pages.dev + 127.0.0.1:47891
/// Writes to HKLM when elevated as Administrator, or falls back cleanly to HKCU when standard user.
/// Always backs up existing values to %AppData%\Zapor\policy-backup.json and restores atomically.
/// </summary>
public sealed class BrowserPolicyGuard
{
    private const string BlocklistSubKeyName = "URLBlocklist";
    private const string AllowlistSubKeyName = "URLAllowlist";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] BrowserPolicyPaths =
    [
        @"SOFTWARE\Policies\Google\Chrome",
        @"SOFTWARE\Policies\Microsoft\Edge",
        @"SOFTWARE\Policies\BraveSoftware\Brave"
    ];

    private readonly AllowlistDomainMatcher _domainMatcher = new();
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    public static string DefaultBackupPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Zapor",
            "policy-backup.json");

    public bool IsElevated
    {
        get
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }

    public string TargetHiveName => IsElevated ? "HKLM" : "HKCU";

    public async Task<BrowserPolicyApplyResult> ApplyLockdownPolicyAsync(
        AllowlistConfig allowlist,
        string? backupPath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowlist);
        cancellationToken.ThrowIfCancellationRequested();

        if (!OperatingSystem.IsWindows())
        {
            return new BrowserPolicyApplyResult(false, "N/A", 0, 0, "Browser Policy unavailable on non-Windows OS");
        }

        var resolvedBackupPath = string.IsNullOrWhiteSpace(backupPath) ? DefaultBackupPath : backupPath;
        var allowPatterns = BuildAllowlistPatterns(allowlist);

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var preferredHive = IsElevated ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
            var preferredHiveName = preferredHive == RegistryHive.LocalMachine ? "HKLM" : "HKCU";

            try
            {
                ApplyToHive(preferredHive, preferredHiveName, allowPatterns, resolvedBackupPath);
                return new BrowserPolicyApplyResult(
                    Applied: true,
                    HiveName: preferredHiveName,
                    BrowserCount: BrowserPolicyPaths.Length,
                    AllowedPatternCount: allowPatterns.Count,
                    StatusMessage: $"Strict Browser Policy Armed ({preferredHiveName} · {allowPatterns.Count} allowed)");
            }
            catch (UnauthorizedAccessException) when (preferredHive == RegistryHive.LocalMachine)
            {
                // Fall back cleanly to HKCU if HKLM write is unexpectedly blocked.
                ApplyToHive(RegistryHive.CurrentUser, "HKCU", allowPatterns, resolvedBackupPath);
                return new BrowserPolicyApplyResult(
                    Applied: true,
                    HiveName: "HKCU",
                    BrowserCount: BrowserPolicyPaths.Length,
                    AllowedPatternCount: allowPatterns.Count,
                    StatusMessage: $"Strict Browser Policy Armed (HKCU fallback · {allowPatterns.Count} allowed)");
            }
            catch (Exception ex)
            {
                return new BrowserPolicyApplyResult(
                    Applied: false,
                    HiveName: preferredHiveName,
                    BrowserCount: 0,
                    AllowedPatternCount: allowPatterns.Count,
                    StatusMessage: $"Browser Policy unavailable: {ex.Message}");
            }
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task RestoreAsync(string? backupPath = null, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var resolvedBackupPath = string.IsNullOrWhiteSpace(backupPath) ? DefaultBackupPath : backupPath;
        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RestoreCore(resolvedBackupPath);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public void RestoreSynchronously(string? backupPath = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var resolvedBackupPath = string.IsNullOrWhiteSpace(backupPath) ? DefaultBackupPath : backupPath;
        try
        {
            RestoreCore(resolvedBackupPath);
        }
        catch
        {
            // Never mask shutdown or crash teardown.
        }
    }

    public async Task<bool> RecoverOrphanedBackupIfNeededAsync(
        string? backupPath = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var resolvedBackupPath = string.IsNullOrWhiteSpace(backupPath) ? DefaultBackupPath : backupPath;
        if (!File.Exists(resolvedBackupPath))
        {
            return false;
        }

        await RestoreAsync(resolvedBackupPath, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public IReadOnlyList<string> BuildAllowlistPatterns(AllowlistConfig allowlist)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        void AddPattern(string raw)
        {
            var cleaned = raw.Trim();
            if (!string.IsNullOrEmpty(cleaned) && seen.Add(cleaned))
            {
                result.Add(cleaned);
            }
        }

        foreach (var rawDomain in allowlist.AllowedDomains)
        {
            var normalized = _domainMatcher.NormalizeHost(rawDomain);
            if (!string.IsNullOrEmpty(normalized))
            {
                AddPattern(normalized);
            }
        }

        // Always keep Zapor's blocked page and local loopback redirector reachable.
        AddPattern("zapor.pages.dev");
        AddPattern($"{ZaporConstants.LoopbackHost}:{ZaporConstants.DefaultRedirectPort}");

        return result;
    }

    private static void ApplyToHive(
        RegistryHive hive,
        string hiveName,
        IReadOnlyList<string> allowPatterns,
        string backupPath)
    {
        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);

        // Save backup first (never overwrite an un-restored backup from a prior crash).
        if (!File.Exists(backupPath))
        {
            var backup = new BrowserPolicyBackup
            {
                Hive = hiveName,
                CreatedAt = DateTimeOffset.UtcNow,
                Keys = BrowserPolicyPaths.Select(path => CaptureKeyBackup(baseKey, path)).ToList()
            };

            WriteBackupAtomically(backupPath, backup);
        }

        foreach (var browserPath in BrowserPolicyPaths)
        {
            using var browserKey = baseKey.CreateSubKey(browserPath, writable: true)
                ?? throw new InvalidOperationException($"Unable to open registry key {hiveName}\\{browserPath}");

            // URLBlocklist = ["*"] — default-deny ALL websites.
            using (var blockKey = browserKey.CreateSubKey(BlocklistSubKeyName, writable: true))
            {
                if (blockKey is not null)
                {
                    ClearAllValues(blockKey);
                    blockKey.SetValue("1", "*", RegistryValueKind.String);
                }
            }

            // URLAllowlist = user's allowed domains + zapor.pages.dev + 127.0.0.1:47891.
            using (var allowKey = browserKey.CreateSubKey(AllowlistSubKeyName, writable: true))
            {
                if (allowKey is not null)
                {
                    ClearAllValues(allowKey);
                    for (var i = 0; i < allowPatterns.Count; i++)
                    {
                        allowKey.SetValue((i + 1).ToString(), allowPatterns[i], RegistryValueKind.String);
                    }
                }
            }
        }
    }

    private static void RestoreCore(string backupPath)
    {
        if (!File.Exists(backupPath))
        {
            return;
        }

        var json = File.ReadAllText(backupPath, Encoding.UTF8);
        var backup = JsonSerializer.Deserialize<BrowserPolicyBackup>(json, JsonOptions);
        if (backup is null)
        {
            File.Delete(backupPath);
            return;
        }

        var hive = string.Equals(backup.Hive, "HKLM", StringComparison.OrdinalIgnoreCase)
            ? RegistryHive.LocalMachine
            : RegistryHive.CurrentUser;

        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
        foreach (var keyBackup in backup.Keys)
        {
            if (string.IsNullOrWhiteSpace(keyBackup.SubKeyPath))
            {
                continue;
            }

            using var browserKey = baseKey.OpenSubKey(keyBackup.SubKeyPath, writable: true);
            if (browserKey is null)
            {
                continue;
            }

            RestoreListSubKey(browserKey, BlocklistSubKeyName, keyBackup.BlocklistKeyExisted, keyBackup.BlocklistValues);
            RestoreListSubKey(browserKey, AllowlistSubKeyName, keyBackup.AllowlistKeyExisted, keyBackup.AllowlistValues);

            // Clean up empty parent browser policy key if we created it and nothing else lives in it.
            var shouldDeleteParent = !keyBackup.BlocklistKeyExisted
                && !keyBackup.AllowlistKeyExisted
                && browserKey.SubKeyCount == 0
                && browserKey.ValueCount == 0;

            if (shouldDeleteParent)
            {
                browserKey.Dispose();
                TryDeleteEmptySubKey(baseKey, keyBackup.SubKeyPath);
            }
        }

        if (File.Exists(backupPath))
        {
            File.Delete(backupPath);
        }
    }

    private static BrowserPolicyKeyBackup CaptureKeyBackup(RegistryKey baseKey, string subKeyPath)
    {
        var result = new BrowserPolicyKeyBackup { SubKeyPath = subKeyPath };

        using var browserKey = baseKey.OpenSubKey(subKeyPath, writable: false);
        if (browserKey is null)
        {
            return result;
        }

        using (var blockKey = browserKey.OpenSubKey(BlocklistSubKeyName, writable: false))
        {
            if (blockKey is not null)
            {
                result.BlocklistKeyExisted = true;
                ReadStringValues(blockKey, result.BlocklistValues);
            }
        }

        using (var allowKey = browserKey.OpenSubKey(AllowlistSubKeyName, writable: false))
        {
            if (allowKey is not null)
            {
                result.AllowlistKeyExisted = true;
                ReadStringValues(allowKey, result.AllowlistValues);
            }
        }

        return result;
    }

    private static void RestoreListSubKey(
        RegistryKey browserKey,
        string subKeyName,
        bool existedBefore,
        Dictionary<string, string> originalValues)
    {
        if (!existedBefore)
        {
            browserKey.DeleteSubKeyTree(subKeyName, throwOnMissingSubKey: false);
            return;
        }

        using var listKey = browserKey.CreateSubKey(subKeyName, writable: true);
        if (listKey is null)
        {
            return;
        }

        ClearAllValues(listKey);
        foreach (var (name, value) in originalValues)
        {
            listKey.SetValue(name, value, RegistryValueKind.String);
        }
    }

    private static void ReadStringValues(RegistryKey key, Dictionary<string, string> target)
    {
        foreach (var name in key.GetValueNames())
        {
            var value = key.GetValue(name)?.ToString();
            if (value is not null)
            {
                target[name] = value;
            }
        }
    }

    private static void ClearAllValues(RegistryKey key)
    {
        foreach (var name in key.GetValueNames())
        {
            key.DeleteValue(name, throwOnMissingValue: false);
        }
    }

    private static void TryDeleteEmptySubKey(RegistryKey baseKey, string subKeyPath)
    {
        try
        {
            using var check = baseKey.OpenSubKey(subKeyPath, writable: false);
            if (check is { SubKeyCount: 0, ValueCount: 0 })
            {
                check.Dispose();
                baseKey.DeleteSubKey(subKeyPath, throwOnMissingSubKey: false);
            }
        }
        catch
        {
            // Leave parent key intact if restricted or non-empty.
        }
    }

    private static void WriteBackupAtomically(string backupPath, BrowserPolicyBackup backup)
    {
        var directory = Path.GetDirectoryName(backupPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = backupPath + ".tmp";
        var json = JsonSerializer.Serialize(backup, JsonOptions);
        File.WriteAllText(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, backupPath, overwrite: true);
    }
}
