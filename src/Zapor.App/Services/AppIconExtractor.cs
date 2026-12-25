using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Zapor.Core.Models;

namespace Zapor.App.Services;

/// <summary>
/// Resolves real Windows executable paths and extracts native icons via
/// System.Drawing.Icon.ExtractAssociatedIcon converted to frozen WPF ImageSource.
/// </summary>
public static class AppIconExtractor
{
    private static readonly ConcurrentDictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(nint hObject);

    public static string? ResolveExecutablePath(AllowedAppEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.ExecutablePath) && File.Exists(entry.ExecutablePath))
        {
            return entry.ExecutablePath;
        }

        var normalized = NormalizeExeStem(entry.ProcessName);
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }

        // 1. Check currently running processes first (exact live icon match).
        try
        {
            var running = Process.GetProcessesByName(normalized);
            try
            {
                foreach (var proc in running)
                {
                    try
                    {
                        var file = proc.MainModule?.FileName;
                        if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
                        {
                            return file;
                        }
                    }
                    catch
                    {
                        // Ignore elevated/protected process access denials.
                    }
                }
            }
            finally
            {
                foreach (var proc in running)
                {
                    proc.Dispose();
                }
            }
        }
        catch
        {
            // Ignore process enumeration failures.
        }

        // 2. Check Windows App Paths registry entries (chrome.exe, msedge.exe, brave.exe, etc.).
        var exeName = normalized + ".exe";
        var fromRegistry = TryResolveFromAppPaths(exeName);
        if (fromRegistry is not null)
        {
            return fromRegistry;
        }

        // 3. Probe common install folders for popular study apps & browsers.
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);

        string[] candidates = normalized.ToLowerInvariant() switch
        {
            "code" =>
            [
                Path.Combine(localAppData, "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(programFiles, "Microsoft VS Code", "Code.exe")
            ],
            "sumatrapdf" =>
            [
                Path.Combine(localAppData, "SumatraPDF", "SumatraPDF.exe"),
                Path.Combine(programFiles, "SumatraPDF", "SumatraPDF.exe")
            ],
            "msedge" =>
            [
                Path.Combine(programFilesX86, "Microsoft", "Edge", "Application", "msedge.exe"),
                Path.Combine(programFiles, "Microsoft", "Edge", "Application", "msedge.exe")
            ],
            "chrome" =>
            [
                Path.Combine(programFiles, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(programFilesX86, "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(localAppData, "Google", "Chrome", "Application", "chrome.exe")
            ],
            "brave" =>
            [
                Path.Combine(programFiles, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"),
                Path.Combine(programFilesX86, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"),
                Path.Combine(localAppData, "BraveSoftware", "Brave-Browser", "Application", "brave.exe")
            ],
            "firefox" =>
            [
                Path.Combine(programFiles, "Mozilla Firefox", "firefox.exe"),
                Path.Combine(programFilesX86, "Mozilla Firefox", "firefox.exe")
            ],
            _ =>
            [
                Path.Combine(system32, exeName),
                Path.Combine(localAppData, "Programs", normalized, exeName),
                Path.Combine(programFiles, normalized, exeName),
                Path.Combine(programFilesX86, normalized, exeName)
            ]
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    public static ImageSource? ExtractIcon(string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            return null;
        }

        return IconCache.GetOrAdd(executablePath, static path =>
        {
            try
            {
                using var icon = Icon.ExtractAssociatedIcon(path);
                if (icon is null)
                {
                    return null;
                }

                using var bitmap = icon.ToBitmap();
                var hBitmap = bitmap.GetHbitmap();
                try
                {
                    var source = Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        0,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    source.Freeze();
                    return source;
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
            catch
            {
                return null;
            }
        });
    }

    private static string? TryResolveFromAppPaths(string exeName)
    {
        var subPath = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{exeName}";
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
                using var key = baseKey.OpenSubKey(subPath, writable: false);
                var value = key?.GetValue(null)?.ToString()?.Trim('"');
                if (!string.IsNullOrWhiteSpace(value) && File.Exists(value))
                {
                    return value;
                }
            }
            catch
            {
                // Ignore restricted registry reads.
            }
        }

        return null;
    }

    private static string NormalizeExeStem(string raw)
    {
        var trimmed = raw.Trim();
        var file = Path.GetFileName(trimmed);
        return file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? file[..^4]
            : file;
    }
}
