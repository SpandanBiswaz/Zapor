using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Zapor.Watcher.Services;

/// <summary>
/// Real Win32 foreground window and process monitor using:
///   GetForegroundWindow, GetWindowThreadProcessId, IsIconic, GetWindowRect,
///   MonitorFromWindow, GetMonitorInfo, EnumChildWindows, Process.GetProcessById,
///   and QueryFullProcessImageName.
/// </summary>
public sealed class Win32ProcessMonitor : IProcessMonitor
{
    private const uint MonitorDefaultToNearest = 2;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const int SwRestore = 9;
    private const int BoundsTolerancePx = 18;

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")]
    private static extern nint GetForegroundWindowNative();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsZoomed(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hWnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(nint hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumChildWindows(nint hWndParent, EnumWindowsProc lpEnumFunc, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint hProcess, uint dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint hObject);

    public ForegroundWindowSnapshot? GetForegroundWindow()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var hwnd = GetForegroundWindowNative();
        if (hwnd == 0)
        {
            return null;
        }

        _ = GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0)
        {
            return null;
        }

        var processInfo = ResolveProcessInfo((int)pid);
        if (processInfo is null)
        {
            return null;
        }

        var (resolvedPid, processName, exePath) = processInfo.Value;

        // Unwrap UWP apps hosted inside ApplicationFrameHost (e.g., SystemSettings / Settings).
        if (processName.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
        {
            var hostedChild = TryResolveUwpHostedProcess(hwnd, pid);
            if (hostedChild is not null)
            {
                (resolvedPid, processName, exePath) = hostedChild.Value;
            }
        }

        var isVisible = IsWindowVisible(hwnd);
        var isMinimized = IsIconic(hwnd);
        var isMaximized = IsZoomed(hwnd);
        var isFullscreen = IsWindowCoveringMonitor(hwnd, requireFullMonitorRect: true);
        var title = ReadWindowTitle(hwnd);

        return new ForegroundWindowSnapshot(
            ProcessId: resolvedPid,
            ProcessName: processName,
            WindowTitle: title,
            IsMinimized: isMinimized,
            IsFullscreen: isFullscreen,
            WindowHandle: hwnd,
            ExecutablePath: exePath,
            IsVisible: isVisible,
            IsMaximized: isMaximized || isFullscreen);
    }

    public IReadOnlyList<string> GetRunningProcessNames()
    {
        try
        {
            return Process.GetProcesses()
                .Select(p =>
                {
                    try
                    {
                        return p.ProcessName;
                    }
                    finally
                    {
                        p.Dispose();
                    }
                })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public bool IsWindowMinimized(nint windowHandle)
    {
        if (!OperatingSystem.IsWindows() || windowHandle == 0)
        {
            return false;
        }

        return IsWindow(windowHandle) && IsIconic(windowHandle);
    }

    public bool IsWindowValid(nint windowHandle)
    {
        if (!OperatingSystem.IsWindows() || windowHandle == 0)
        {
            return false;
        }

        return IsWindow(windowHandle);
    }

    public bool IsWindowFullscreenOrMaximized(nint windowHandle)
    {
        if (!OperatingSystem.IsWindows() || windowHandle == 0 || !IsWindow(windowHandle))
        {
            return false;
        }

        if (IsIconic(windowHandle))
        {
            return false;
        }

        return IsZoomed(windowHandle) || IsWindowCoveringMonitor(windowHandle, requireFullMonitorRect: false);
    }

    public bool TryFocusWindow(nint windowHandle)
    {
        if (!OperatingSystem.IsWindows() || windowHandle == 0 || !IsWindow(windowHandle))
        {
            return false;
        }

        if (IsIconic(windowHandle))
        {
            ShowWindow(windowHandle, SwRestore);
        }

        return SetForegroundWindow(windowHandle);
    }

    private static (int Pid, string Name, string? ExePath)? ResolveProcessInfo(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            var name = process.ProcessName;
            string? exePath = TryGetExecutablePath(process, (uint)pid);
            return (pid, name, exePath);
        }
        catch
        {
            return null;
        }
    }

    private static (int Pid, string Name, string? ExePath)? TryResolveUwpHostedProcess(nint frameHwnd, uint framePid)
    {
        uint childPid = 0;
        EnumChildWindows(frameHwnd, (childHwnd, lParam) =>
        {
            _ = GetWindowThreadProcessId(childHwnd, out var candidatePid);
            if (candidatePid != 0 && candidatePid != framePid)
            {
                childPid = candidatePid;
                return false;
            }

            return true;
        }, 0);

        if (childPid == 0)
        {
            return null;
        }

        return ResolveProcessInfo((int)childPid);
    }

    private static string? TryGetExecutablePath(Process process, uint pid)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            // Fall through to QueryFullProcessImageName for elevated/protected processes.
        }

        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == 0)
        {
            return null;
        }

        try
        {
            var sb = new StringBuilder(1024);
            var size = sb.Capacity;
            return QueryFullProcessImageName(handle, 0, sb, ref size) && size > 0
                ? sb.ToString(0, size)
                : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static bool IsWindowCoveringMonitor(nint hwnd, bool requireFullMonitorRect)
    {
        if (!GetWindowRect(hwnd, out var rect))
        {
            return false;
        }

        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == 0)
        {
            return false;
        }

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return false;
        }

        var target = requireFullMonitorRect ? info.rcMonitor : info.rcWork;
        var coversTarget = rect.Left <= target.Left + BoundsTolerancePx
            && rect.Top <= target.Top + BoundsTolerancePx
            && rect.Right >= target.Right - BoundsTolerancePx
            && rect.Bottom >= target.Bottom - BoundsTolerancePx;

        if (coversTarget)
        {
            return true;
        }

        if (!requireFullMonitorRect)
        {
            return rect.Left <= info.rcMonitor.Left + BoundsTolerancePx
                && rect.Top <= info.rcMonitor.Top + BoundsTolerancePx
                && rect.Right >= info.rcMonitor.Right - BoundsTolerancePx
                && rect.Bottom >= info.rcMonitor.Bottom - BoundsTolerancePx;
        }

        return false;
    }

    private static string ReadWindowTitle(nint hwnd)
    {
        try
        {
            var len = GetWindowTextLength(hwnd);
            if (len <= 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(len + 1, 512));
            var copied = GetWindowText(hwnd, sb, sb.Capacity);
            return copied > 0 ? sb.ToString(0, copied) : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
