using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Core foreground-window, minimize, and fullscreen-exit enforcement engine.
/// Can be run directly inside Zapor.App (single-file EXE mode) or hosted inside the
/// standalone Zapor.Watcher Windows Service — in both cases violations are delivered
/// over the ZaporLockPipe named pipe.
/// </summary>
public sealed class WindowWatcherEngine : IDisposable
{
    public static readonly TimeSpan DefaultPollInterval = TimeSpan.FromMilliseconds(250);
    public static readonly TimeSpan DefaultDebounceInterval = TimeSpan.FromMilliseconds(800);

    private readonly IProcessMonitor _processMonitor;
    private readonly IIpcNotifier _ipcNotifier;
    private readonly Func<AllowlistConfig> _allowlistProvider;
    private readonly Func<bool> _isLockActiveProvider;
    private readonly Func<bool> _enforceFullscreenProvider;
    private readonly Func<bool> _isOverlayActiveProvider;
    private readonly TimeSpan _pollInterval;
    private readonly TimeSpan _debounceInterval;
    private readonly object _stateLock = new();

    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    private nint _lockedStudyHwnd;
    private string _lockedStudyProcessName = string.Empty;
    private bool _lockedStudyWasFullscreen;
    private bool _minimizedReportedForCurrentState;
    private bool _fullscreenExitReportedForCurrentState;
    private DateTimeOffset _lastTriggerUtc = DateTimeOffset.MinValue;
    private bool _disposed;

    public WindowWatcherEngine(
        IProcessMonitor processMonitor,
        IIpcNotifier ipcNotifier,
        Func<AllowlistConfig> allowlistProvider,
        Func<bool> isLockActiveProvider,
        Func<bool>? enforceFullscreenProvider = null,
        Func<bool>? isOverlayActiveProvider = null,
        TimeSpan? pollInterval = null,
        TimeSpan? debounceInterval = null)
    {
        _processMonitor = processMonitor ?? throw new ArgumentNullException(nameof(processMonitor));
        _ipcNotifier = ipcNotifier ?? throw new ArgumentNullException(nameof(ipcNotifier));
        _allowlistProvider = allowlistProvider ?? throw new ArgumentNullException(nameof(allowlistProvider));
        _isLockActiveProvider = isLockActiveProvider ?? throw new ArgumentNullException(nameof(isLockActiveProvider));
        _enforceFullscreenProvider = enforceFullscreenProvider ?? (() => false);
        _isOverlayActiveProvider = isOverlayActiveProvider ?? (() => false);
        _pollInterval = pollInterval ?? DefaultPollInterval;
        _debounceInterval = debounceInterval ?? DefaultDebounceInterval;
    }

    public bool IsRunning => _loopTask is { IsCompleted: false };

    public nint LastAllowedWindowHandle
    {
        get
        {
            lock (_stateLock)
            {
                return _lockedStudyHwnd;
            }
        }
    }

    public string LastAllowedProcessName
    {
        get
        {
            lock (_stateLock)
            {
                return _lockedStudyProcessName;
            }
        }
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_stateLock)
        {
            if (IsRunning)
            {
                return;
            }

            ResetTrackingStateLocked();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;
            _loopTask = Task.Run(() => RunLoopAsync(token), CancellationToken.None);
        }
    }

    public async Task StopAsync()
    {
        Task? loopTask;
        CancellationTokenSource? cts;
        lock (_stateLock)
        {
            cts = _cts;
            loopTask = _loopTask;
            _cts = null;
            _loopTask = null;
            ResetTrackingStateLocked();
        }

        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // Ignore cancellation failures during shutdown.
            }
        }

        if (loopTask is not null)
        {
            try
            {
                await loopTask.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort drain.
            }
        }

        cts?.Dispose();
    }

    public bool TryReturnToLastAllowedApp()
    {
        nint hwnd;
        lock (_stateLock)
        {
            hwnd = _lockedStudyHwnd;
        }

        return hwnd != 0 && _processMonitor.TryFocusWindow(hwnd);
    }

    private void ResetTrackingStateLocked()
    {
        _lockedStudyHwnd = 0;
        _lockedStudyProcessName = string.Empty;
        _lockedStudyWasFullscreen = false;
        _minimizedReportedForCurrentState = false;
        _fullscreenExitReportedForCurrentState = false;
        _lastTriggerUtc = DateTimeOffset.MinValue;
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_pollInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await EvaluateOnceAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on session unlock or shutdown.
        }
    }

    internal async Task EvaluateOnceAsync(CancellationToken cancellationToken)
    {
        if (!_isLockActiveProvider())
        {
            lock (_stateLock)
            {
                ResetTrackingStateLocked();
            }

            return;
        }

        if (_isOverlayActiveProvider())
        {
            return;
        }

        var allowlist = _allowlistProvider();
        var enforceFullscreen = _enforceFullscreenProvider();

        // 1. Check whether the tracked locked study window was minimized.
        nint trackedHwnd;
        string trackedName;
        bool wasFullscreen;
        bool alreadyReportedMin;
        bool alreadyReportedFs;
        lock (_stateLock)
        {
            trackedHwnd = _lockedStudyHwnd;
            trackedName = _lockedStudyProcessName;
            wasFullscreen = _lockedStudyWasFullscreen;
            alreadyReportedMin = _minimizedReportedForCurrentState;
            alreadyReportedFs = _fullscreenExitReportedForCurrentState;
        }

        if (trackedHwnd != 0)
        {
            if (!_processMonitor.IsWindowValid(trackedHwnd))
            {
                lock (_stateLock)
                {
                    if (_lockedStudyHwnd == trackedHwnd)
                    {
                        _lockedStudyHwnd = 0;
                        _lockedStudyProcessName = string.Empty;
                        _lockedStudyWasFullscreen = false;
                        _minimizedReportedForCurrentState = false;
                        _fullscreenExitReportedForCurrentState = false;
                    }
                }
            }
            else if (_processMonitor.IsWindowMinimized(trackedHwnd))
            {
                if (!alreadyReportedMin && TryAcquireDebounce())
                {
                    lock (_stateLock)
                    {
                        _minimizedReportedForCurrentState = true;
                        _lockedStudyWasFullscreen = false;
                    }

                    var label = string.IsNullOrWhiteSpace(trackedName)
                        ? "Minimized locked window"
                        : $"Minimized locked window ({trackedName})";
                    await _ipcNotifier.NotifyBlockedAsync(BlockReason.LockedWindowMinimized, label, cancellationToken)
                        .ConfigureAwait(false);
                    return;
                }
            }
            else
            {
                if (alreadyReportedMin)
                {
                    lock (_stateLock)
                    {
                        _minimizedReportedForCurrentState = false;
                    }
                }
            }
        }

        // 2. Poll the active foreground window.
        var snapshot = _processMonitor.GetForegroundWindow();
        if (snapshot is null || !snapshot.IsVisible)
        {
            return;
        }

        var isZapor = WindowsSystemAllowlist.IsZaporProcess(snapshot.ProcessId, snapshot.ProcessName);
        var isExplicitStudyApp = !isZapor &&
            WindowsSystemAllowlist.IsExplicitlyOnUserAllowlist(snapshot.ProcessName, snapshot.ExecutablePath, allowlist);
        var isAllowed = isZapor || isExplicitStudyApp ||
            WindowsSystemAllowlist.IsAutoAllowedSystemProcess(snapshot.ProcessName, snapshot.ExecutablePath, snapshot.IsVisible);

        if (isExplicitStudyApp)
        {
            var isFullNow = snapshot.IsFullscreen || snapshot.IsMaximized ||
                _processMonitor.IsWindowFullscreenOrMaximized(snapshot.WindowHandle);

            var switchedHandle = trackedHwnd != snapshot.WindowHandle;
            lock (_stateLock)
            {
                _lockedStudyHwnd = snapshot.WindowHandle;
                _lockedStudyProcessName = snapshot.ProcessName;
                if (switchedHandle)
                {
                    _minimizedReportedForCurrentState = false;
                    _fullscreenExitReportedForCurrentState = false;
                    _lockedStudyWasFullscreen = isFullNow;
                }
                else if (isFullNow)
                {
                    _lockedStudyWasFullscreen = true;
                    _fullscreenExitReportedForCurrentState = false;
                }
            }

            // Detect exiting fullscreen/maximized bounds on the locked study window.
            if (enforceFullscreen && !switchedHandle && wasFullscreen && !isFullNow && !alreadyReportedFs)
            {
                if (TryAcquireDebounce())
                {
                    lock (_stateLock)
                    {
                        _fullscreenExitReportedForCurrentState = true;
                    }

                    var label = string.IsNullOrWhiteSpace(snapshot.ProcessName)
                        ? "Exited fullscreen"
                        : $"Exited fullscreen ({snapshot.ProcessName})";
                    await _ipcNotifier.NotifyBlockedAsync(BlockReason.LockedWindowExitedFullscreen, label, cancellationToken)
                        .ConfigureAwait(false);
                }
            }

            return;
        }

        if (isAllowed)
        {
            // Zapor itself or auto-allowed Windows/Microsoft OS shell & services.
            return;
        }

        // 3. Non-allowed foreground application detected (including Taskmgr, regedit, SystemSettings, browsers).
        if (TryAcquireDebounce())
        {
            var target = string.IsNullOrWhiteSpace(snapshot.ProcessName)
                ? "Unknown app"
                : snapshot.ProcessName;

            await _ipcNotifier.NotifyBlockedAsync(BlockReason.DisallowedAppSwitched, target, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private bool TryAcquireDebounce()
    {
        var now = DateTimeOffset.UtcNow;
        lock (_stateLock)
        {
            if ((now - _lastTriggerUtc) < _debounceInterval)
            {
                return false;
            }

            _lastTriggerUtc = now;
            return true;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignore disposal errors.
        }

        _cts?.Dispose();
    }
}
