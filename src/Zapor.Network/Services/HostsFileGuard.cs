using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using Zapor.Core.Models;
using Zapor.Network.Contracts;

namespace Zapor.Network.Services;

/// <summary>
/// Safe, atomic Windows hosts-file guard helper (requires Administrator elevation to apply).
/// Guarantees backup &amp; restore on session stop, app exit, or crash recovery so the
/// user's networking is never left broken.
/// </summary>
public sealed class HostsFileGuard : IHostsFileGuard
{
    public const string BlockStartMarker = "# >>> ZAPOR LOCKDOWN START";
    public const string BlockEndMarker = "# <<< ZAPOR LOCKDOWN END";

    private static readonly string[] CommonDistractionDomains =
    [
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "youtu.be",
        "instagram.com",
        "www.instagram.com",
        "reddit.com",
        "www.reddit.com",
        "old.reddit.com",
        "x.com",
        "www.x.com",
        "twitter.com",
        "www.twitter.com",
        "facebook.com",
        "www.facebook.com",
        "tiktok.com",
        "www.tiktok.com",
        "netflix.com",
        "www.netflix.com",
        "twitch.tv",
        "www.twitch.tv",
        "discord.com",
        "www.discord.com",
        "snapchat.com",
        "www.snapchat.com",
        "pinterest.com",
        "www.pinterest.com",
        "threads.net",
        "www.threads.net",
        "9gag.com",
        "www.9gag.com",
        "quora.com",
        "www.quora.com",
        "primevideo.com",
        "www.primevideo.com",
        "hotstar.com",
        "www.hotstar.com",
        "disneyplus.com",
        "www.disneyplus.com",
        "store.steampowered.com",
        "epicgames.com",
        "www.epicgames.com",
        "roblox.com",
        "www.roblox.com",
        "poki.com",
        "www.poki.com",
        "web.whatsapp.com",
        "web.telegram.org",
        "telegram.org",
        "open.spotify.com"
    ];

    private readonly AllowlistDomainMatcher _domainMatcher = new();
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    public string HostsFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "drivers",
            "etc",
            "hosts");

    public static string DefaultBackupPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Zapor",
            "hosts.backup");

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

    public async Task BackupAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(HostsFilePath))
            {
                return;
            }

            // Never overwrite an un-restored backup created prior to a crash.
            if (File.Exists(backupPath))
            {
                return;
            }

            var directory = Path.GetDirectoryName(backupPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var original = await File.ReadAllTextAsync(HostsFilePath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
            var cleanOriginal = StripZaporBlock(original);
            await AtomicWriteAsync(backupPath, cleanOriginal, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task ApplyLockdownPolicyAsync(AllowlistConfig allowlist, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(allowlist);

        if (!IsElevated)
        {
            throw new UnauthorizedAccessException("Administrator elevation is required to modify the Windows hosts file.");
        }

        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = File.Exists(HostsFilePath)
                ? await File.ReadAllTextAsync(HostsFilePath, Encoding.UTF8, cancellationToken).ConfigureAwait(false)
                : string.Empty;

            var baseContent = StripZaporBlock(current).TrimEnd();
            var blockedEntries = CommonDistractionDomains
                .Where(domain => !_domainMatcher.IsDomainAllowed(domain, allowlist))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(baseContent))
            {
                sb.AppendLine(baseContent);
                sb.AppendLine();
            }

            sb.AppendLine(BlockStartMarker);
            sb.AppendLine("# Managed automatically by ZAPOR during active lockdown. Do not edit manually.");
            foreach (var domain in blockedEntries)
            {
                sb.Append("127.0.0.1 ").AppendLine(domain);
                sb.Append("::1 ").AppendLine(domain);
            }

            sb.AppendLine(BlockEndMarker);

            await AtomicWriteAsync(HostsFilePath, sb.ToString(), cancellationToken).ConfigureAwait(false);
            FlushDnsCache();
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public async Task RestoreAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        await _ioLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsElevated)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(backupPath) && File.Exists(backupPath))
            {
                var backupContent = await File.ReadAllTextAsync(backupPath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
                var cleanBackup = StripZaporBlock(backupContent);
                await AtomicWriteAsync(HostsFilePath, cleanBackup, cancellationToken).ConfigureAwait(false);
                File.Delete(backupPath);
                FlushDnsCache();
                return;
            }

            if (File.Exists(HostsFilePath))
            {
                var current = await File.ReadAllTextAsync(HostsFilePath, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
                if (current.Contains(BlockStartMarker, StringComparison.Ordinal))
                {
                    var cleaned = StripZaporBlock(current);
                    await AtomicWriteAsync(HostsFilePath, cleaned, cancellationToken).ConfigureAwait(false);
                    FlushDnsCache();
                }
            }
        }
        finally
        {
            _ioLock.Release();
        }
    }

    public void RestoreSynchronously(string backupPath)
    {
        try
        {
            if (!IsElevated)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(backupPath) && File.Exists(backupPath))
            {
                var backupContent = File.ReadAllText(backupPath, Encoding.UTF8);
                AtomicWriteSync(HostsFilePath, StripZaporBlock(backupContent));
                File.Delete(backupPath);
                FlushDnsCache();
                return;
            }

            if (File.Exists(HostsFilePath))
            {
                var current = File.ReadAllText(HostsFilePath, Encoding.UTF8);
                if (current.Contains(BlockStartMarker, StringComparison.Ordinal))
                {
                    AtomicWriteSync(HostsFilePath, StripZaporBlock(current));
                    FlushDnsCache();
                }
            }
        }
        catch
        {
            // Best-effort exit hook; never mask shutdown.
        }
    }

    public async Task RecoverOrphanedBackupIfNeededAsync(string backupPath, CancellationToken cancellationToken = default)
    {
        try
        {
            if (File.Exists(backupPath) ||
                (File.Exists(HostsFilePath) &&
                 (await File.ReadAllTextAsync(HostsFilePath, Encoding.UTF8, cancellationToken).ConfigureAwait(false))
                 .Contains(BlockStartMarker, StringComparison.Ordinal)))
            {
                await RestoreAsync(backupPath, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            // Non-fatal on unprivileged startup.
        }
    }

    public static string StripZaporBlock(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return string.Empty;
        }

        var lines = content.Replace("\r\n", "\n").Split('\n');
        var kept = new List<string>(lines.Length);
        var insideBlock = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Equals(BlockStartMarker, StringComparison.Ordinal))
            {
                insideBlock = true;
                continue;
            }

            if (trimmed.Equals(BlockEndMarker, StringComparison.Ordinal))
            {
                insideBlock = false;
                continue;
            }

            if (!insideBlock)
            {
                kept.Add(line);
            }
        }

        return string.Join(Environment.NewLine, kept).TrimEnd() + Environment.NewLine;
    }

    private static async Task AtomicWriteAsync(string targetPath, string content, CancellationToken cancellationToken)
    {
        var tempPath = targetPath + ".zapor.tmp";
        await File.WriteAllTextAsync(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken).ConfigureAwait(false);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private static void AtomicWriteSync(string targetPath, string content)
    {
        var tempPath = targetPath + ".zapor.tmp";
        File.WriteAllText(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private static void FlushDnsCache()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "ipconfig.exe",
                Arguments = "/flushdns",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            proc?.WaitForExit(3000);
        }
        catch
        {
            // DNS flush failure is non-fatal.
        }
    }
}
