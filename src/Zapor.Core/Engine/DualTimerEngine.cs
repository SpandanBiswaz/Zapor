using Zapor.Core.Models;

namespace Zapor.Core.Engine;

/// <summary>
/// Dual-timer engine separating:
///   1. Current Focus Time — total session countdown (CustomTimer) or count-up (StrictStopwatch).
///      Never resets on distraction slip-ups.
///   2. Deep Focus Time — unbroken streak timer without hitting a blocked app or domain.
///      Resets immediately to 00:00 on every slip-up.
/// </summary>
public sealed class DualTimerEngine
{
    private readonly Func<DateTimeOffset> _utcNow;

    private DateTimeOffset? _sessionStart;
    private DateTimeOffset? _deepFocusStart;
    private TimeSpan _customDuration = TimeSpan.FromHours(1);
    private TimeSpan _bestDeepFocus = TimeSpan.Zero;
    private SessionMode _mode = SessionMode.CustomTimer;
    private bool _isRunning;
    private int _slipUpCount;

    public DualTimerEngine(Func<DateTimeOffset>? utcNow = null)
    {
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public bool IsRunning => _isRunning;
    public SessionMode Mode => _mode;
    public int SlipUpCount => _slipUpCount;
    public TimeSpan BestDeepFocus => _bestDeepFocus;

    public void Start(SessionMode mode, TimeSpan? customDuration = null)
    {
        if (mode == SessionMode.CustomTimer)
        {
            var duration = customDuration ?? TimeSpan.FromHours(1);
            if (duration <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(customDuration),
                    "Custom timer duration must be greater than zero.");
            }

            _customDuration = duration;
        }

        var now = _utcNow();
        _mode = mode;
        _sessionStart = now;
        _deepFocusStart = now;
        _slipUpCount = 0;
        _isRunning = true;
    }

    /// <summary>
    /// Immediately resets Deep Focus Time to 00:00 without touching Current Focus Time.
    /// </summary>
    public void ResetDeepFocus()
    {
        if (!_isRunning)
        {
            return;
        }

        var now = _utcNow();
        UpdateBestDeepFocus(now);
        _deepFocusStart = now;
        _slipUpCount++;
    }

    /// <summary>
    /// Called whenever a blocked app, minimized/un-fullscreened window, or disallowed domain triggers.
    /// Immediately resets Deep Focus Time to 00:00 without affecting Current Focus Time.
    /// </summary>
    public void OnBlocked() => ResetDeepFocus();

    public void Stop()
    {
        if (!_isRunning)
        {
            return;
        }

        UpdateBestDeepFocus(_utcNow());
        _isRunning = false;
    }

    public TimeSpan GetCurrentFocusTime(DateTimeOffset? at = null)
    {
        if (!_isRunning || _sessionStart is null)
        {
            return _mode == SessionMode.CustomTimer ? _customDuration : TimeSpan.Zero;
        }

        var elapsed = (at ?? _utcNow()) - _sessionStart.Value;
        if (elapsed < TimeSpan.Zero)
        {
            elapsed = TimeSpan.Zero;
        }

        if (_mode == SessionMode.CustomTimer)
        {
            var remaining = _customDuration - elapsed;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        return elapsed;
    }

    public TimeSpan GetDeepFocusTime(DateTimeOffset? at = null)
    {
        if (!_isRunning || _deepFocusStart is null)
        {
            return TimeSpan.Zero;
        }

        var elapsed = (at ?? _utcNow()) - _deepFocusStart.Value;
        return elapsed > TimeSpan.Zero ? elapsed : TimeSpan.Zero;
    }

    public bool IsCustomTimerExpired(DateTimeOffset? at = null)
    {
        return _isRunning
            && _mode == SessionMode.CustomTimer
            && GetCurrentFocusTime(at) <= TimeSpan.Zero;
    }

    public ActiveLockState ToActiveLockState() => new()
    {
        SessionStart = _sessionStart,
        DeepFocusStart = _deepFocusStart,
        Mode = _mode,
        DurationSeconds = _customDuration.TotalSeconds,
        IsActive = _isRunning,
        SlipUpCount = _slipUpCount
    };

    public FocusSnapshot CaptureSnapshot(SessionState state, DateTimeOffset? at = null)
    {
        var now = at ?? _utcNow();
        var deep = GetDeepFocusTime(now);
        var best = deep > _bestDeepFocus ? deep : _bestDeepFocus;

        var canEnd = state == SessionState.Idle
            || state == SessionState.Completed
            || (_mode == SessionMode.CustomTimer && IsCustomTimerExpired(now))
            || _mode == SessionMode.StrictStopwatch;

        return new FocusSnapshot(
            State: state,
            Mode: _mode,
            CurrentFocusTime: GetCurrentFocusTime(now),
            DeepFocusTime: deep,
            BestDeepFocus: best,
            SlipUpCount: _slipUpCount,
            IsConfigReadOnly: state is SessionState.ActiveLocked or SessionState.BlockedOverlay,
            CanEndSession: canEnd,
            CapturedAt: now);
    }

    private void UpdateBestDeepFocus(DateTimeOffset now)
    {
        var deep = GetDeepFocusTime(now);
        if (deep > _bestDeepFocus)
        {
            _bestDeepFocus = deep;
        }
    }
}
