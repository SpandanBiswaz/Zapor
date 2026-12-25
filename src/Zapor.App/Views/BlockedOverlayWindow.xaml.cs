using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Zapor.Core.Engine;
using Zapor.Core.Models;

namespace Zapor.App.Views;

public partial class BlockedOverlayWindow : Window
{
    private static readonly nint HwndTopMost = new(-1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpShowWindow = 0x0040;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(nint hWnd, int nIndex, int dwNewLong);

    private readonly DispatcherTimer _roastTimer;
    private readonly DispatcherTimer _topmostGuardTimer;
    private int _roastIndex;
    private bool _allowClose;

    public BlockedOverlayWindow(BlockEvent blockEvent, string? lastAllowedAppName = null)
    {
        InitializeComponent();
        UpdateBlockEvent(blockEvent, lastAllowedAppName);

        _roastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(4)
        };
        _roastTimer.Tick += (_, _) =>
        {
            _roastIndex = (_roastIndex + 1) % RoastMessages.RotatingRoasts.Count;
            RoastMessageText.Text = RoastMessages.At(_roastIndex);
        };
        _roastTimer.Start();

        // Alt+Tab resistance: periodically re-assert topmost & active while the wall is up.
        _topmostGuardTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _topmostGuardTimer.Tick += (_, _) => EnsureOnTop();
        _topmostGuardTimer.Start();
    }

    public bool ReturnToAllowedAppRequested { get; private set; }

    public void UpdateBlockEvent(BlockEvent blockEvent, string? lastAllowedAppName = null)
    {
        HeadlineText.Text = RoastMessages.Headline;
        SubMessageText.Text = RoastMessages.SubMessage;
        TargetStatusText.Text = FormatTriggerReason(blockEvent);
        RoastMessageText.Text = blockEvent.RoastMessage;

        ReturnAllowedButton.Content = string.IsNullOrWhiteSpace(lastAllowedAppName)
            ? "Return to Allowed App"
            : $"Return to {lastAllowedAppName}";
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != 0)
            {
                // Hide from Alt+Tab switcher while keeping the wall fullscreen and topmost.
                var exStyle = GetWindowLong(hwnd, GwlExStyle);
                SetWindowLong(hwnd, GwlExStyle, exStyle | WsExToolWindow);
                SetWindowPos(hwnd, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpShowWindow);
            }
        }
        catch
        {
            // Keep WPF Topmost=true active even if Win32 style adjustment fails.
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!_allowClose)
        {
            Dispatcher.BeginInvoke(EnsureOnTop);
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            // Block Alt+F4 / external close requests; user must use Return buttons.
            e.Cancel = true;
            return;
        }

        _roastTimer.Stop();
        _topmostGuardTimer.Stop();
        base.OnClosing(e);
    }

    private void EnsureOnTop()
    {
        if (_allowClose)
        {
            return;
        }

        Topmost = true;
        if (WindowState != WindowState.Maximized)
        {
            WindowState = WindowState.Maximized;
        }

        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != 0)
            {
                SetWindowPos(hwnd, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpShowWindow);
            }
        }
        catch
        {
            // Ignore transient Win32 focus errors.
        }

        Activate();
    }

    private static string FormatTriggerReason(BlockEvent blockEvent) => blockEvent.Reason switch
    {
        BlockReason.LockedWindowMinimized =>
            blockEvent.Target.Contains("Minimized", StringComparison.OrdinalIgnoreCase)
                ? $"Reason: {blockEvent.Target}"
                : $"Reason: Minimized locked window ({blockEvent.Target})",
        BlockReason.LockedWindowExitedFullscreen =>
            blockEvent.Target.Contains("fullscreen", StringComparison.OrdinalIgnoreCase)
                ? $"Reason: {blockEvent.Target}"
                : $"Reason: Exited fullscreen ({blockEvent.Target})",
        BlockReason.DisallowedDomainVisited =>
            $"Blocked site: {blockEvent.Target}",
        _ =>
            $"Blocked app: {blockEvent.Target}"
    };

    private void OnReturnToAllowedClicked(object sender, RoutedEventArgs e)
    {
        ReturnToAllowedAppRequested = true;
        _allowClose = true;
        Close();
    }

    private void OnBackToZaporClicked(object sender, RoutedEventArgs e)
    {
        ReturnToAllowedAppRequested = false;
        _allowClose = true;
        Close();
    }
}
