using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Centralized Windows / Microsoft OS shell &amp; background-service allowlist.
/// Ensures Zapor never self-lockouts or spams BLOCKED! on essential OS components,
/// while keeping bypass/distraction tools (Taskmgr, regedit, SystemSettings, terminals,
/// non-allowlisted browsers) blocked unless explicitly added by the user.
/// </summary>
public static class WindowsSystemAllowlist
{
    private static readonly string System32Dir = NormalizeDirectory(
        Environment.GetFolderPath(Environment.SpecialFolder.System));

    private static readonly string SysWow64Dir = NormalizeDirectory(
        Environment.GetFolderPath(Environment.SpecialFolder.SystemX86));

    private const string LiteralSystem32 = @"C:\Windows\System32\";
    private const string LiteralSysWow64 = @"C:\Windows\SysWOW64\";

    public static readonly HashSet<string> ZaporSelfProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Zapor.App",
        "Zapor.Watcher",
        "Zapor-v1.0.0-win-x64",
        "Zapor"
    };

    /// <summary>
    /// Core Windows/Microsoft OS shell and background services auto-allowed during lockdown.
    /// </summary>
    public static readonly HashSet<string> CoreSystemShellProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer",
        "dwm",
        "ShellExperienceHost",
        "StartMenuExperienceHost",
        "SearchHost",
        "SearchApp",
        "TextInputHost",
        "ApplicationFrameHost",
        "LockApp",
        "LogonUI",
        "csrss",
        "wininit",
        "winlogon",
        "services",
        "lsass",
        "svchost",
        "smss",
        "conhost",
        "RuntimeBroker",
        "taskhostw",
        "sihost",
        "ctfmon",
        "fontdrvhost",
        "audiodg",
        "spoolsv",
        "SecurityHealthSystray",
        "MsMpEng",
        "NisSrv",
        "dllhost",
        "WmiPrvSE",
        "backgroundTaskHost",
        "Widgets",
        "WidgetService",
        "CrossDeviceService",
        "ShellHost",
        "SystemSettingsBroker"
    };

    /// <summary>
    /// Bypass/distraction tools that live under System32/SysWOW64 (or Windows) and MUST stay
    /// blocked during lockdown unless the user explicitly adds them to the Allowlist.
    /// </summary>
    public static readonly HashSet<string> SystemBypassExceptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "cmd",
        "powershell",
        "pwsh",
        "wt",
        "taskmgr",
        "regedit",
        "mmc",
        "control",
        "SystemSettings",
        "msedge"
    };

    public static string NormalizeProcessName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return string.Empty;
        }

        var trimmed = rawName.Trim();
        var fileName = Path.GetFileName(trimmed);
        return fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^4]
            : fileName;
    }

    public static bool IsZaporProcess(int processId, string processName)
    {
        if (processId == Environment.ProcessId)
        {
            return true;
        }

        var normalized = NormalizeProcessName(processName);
        return ZaporSelfProcesses.Contains(normalized)
            || normalized.StartsWith("Zapor-v", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsExplicitlyOnUserAllowlist(string processName, string? executablePath, AllowlistConfig allowlist)
    {
        var normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized))
        {
            return false;
        }

        foreach (var entry in allowlist.AllowedApps)
        {
            var allowedName = NormalizeProcessName(entry.ProcessName);
            if (!string.IsNullOrEmpty(allowedName) &&
                normalized.Equals(allowedName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(entry.ExecutablePath) &&
                !string.IsNullOrWhiteSpace(executablePath) &&
                string.Equals(
                    Path.GetFullPath(entry.ExecutablePath),
                    Path.GetFullPath(executablePath),
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Support bare entries added as display name matching process name (e.g., "Code", "SumatraPDF").
            var allowedDisplay = NormalizeProcessName(entry.DisplayName);
            if (!string.IsNullOrEmpty(allowedDisplay) &&
                normalized.Equals(allowedDisplay, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsAutoAllowedSystemProcess(string processName, string? executablePath, bool hasVisibleTopLevelWindow)
    {
        var normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized))
        {
            return true;
        }

        // Background daemons/services without a visible top-level window are always ignored.
        if (!hasVisibleTopLevelWindow)
        {
            return true;
        }

        // Bypass/distraction tools are NEVER auto-allowed (only user Allowlist can permit them).
        if (SystemBypassExceptions.Contains(normalized))
        {
            return false;
        }

        if (CoreSystemShellProcesses.Contains(normalized))
        {
            return true;
        }

        // Allow processes residing under C:\Windows\System32\ or C:\Windows\SysWOW64\
        // unless they appeared in SystemBypassExceptions above.
        if (IsUnderSystemDirectory(executablePath))
        {
            return true;
        }

        return false;
    }

    public static bool IsUnderSystemDirectory(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            return false;
        }

        return executablePath.StartsWith(LiteralSystem32, StringComparison.OrdinalIgnoreCase)
            || executablePath.StartsWith(LiteralSysWow64, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(System32Dir) && executablePath.StartsWith(System32Dir, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(SysWow64Dir) && executablePath.StartsWith(SysWow64Dir, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsProcessAllowed(
        int processId,
        string processName,
        string? executablePath,
        bool hasVisibleTopLevelWindow,
        AllowlistConfig allowlist)
    {
        if (IsZaporProcess(processId, processName))
        {
            return true;
        }

        if (IsExplicitlyOnUserAllowlist(processName, executablePath, allowlist))
        {
            return true;
        }

        return IsAutoAllowedSystemProcess(processName, executablePath, hasVisibleTopLevelWindow);
    }

    private static string NormalizeDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        return path.EndsWith(Path.DirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
    }
}
