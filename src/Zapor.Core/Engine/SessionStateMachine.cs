using Zapor.Core.Models;

namespace Zapor.Core.Engine;

/// <summary>
/// Enforces lockdown lifecycle transitions and anti-bypass rules:
///   - Allowlist and mode settings are strictly read-only while locked.
///   - CustomTimer mode cannot be ended before 00:00.
///   - StrictStopwatch mode requires explicit high-friction confirmation.
///   - Every block trigger resets Deep Focus Time immediately to 00:00.
/// </summary>
public sealed class SessionStateMachine
{
    private readonly DualTimerEngine _timerEngine;
    private readonly Func<DateTimeOffset> _utcNow;

    public SessionStateMachine(DualTimerEngine timerEngine, Func<DateTimeOffset>? utcNow = null)
    {
        _timerEngine = timerEngine ?? throw new ArgumentNullException(nameof(timerEngine));
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public SessionState State { get; private set; } = SessionState.Idle;
    public BlockEvent? LastBlockEvent { get; private set; }
    public bool IsConfigurationLocked => State is SessionState.ActiveLocked or SessionState.BlockedOverlay;

    public event EventHandler<FocusSnapshot>? StateChanged;
    public event EventHandler<BlockEvent>? DistractionBlocked;

    public void StartLockdown(SessionMode mode, TimeSpan? customDuration = null)
    {
        if (IsConfigurationLocked)
        {
            throw new InvalidOperationException("Cannot start a new session while lockdown is active.");
        }

        _timerEngine.Start(mode, customDuration);
        LastBlockEvent = null;
        State = SessionState.ActiveLocked;
        RaiseStateChanged();
    }

    public BlockEvent TriggerBlock(BlockReason reason, string target)
    {
        if (!IsConfigurationLocked)
        {
            throw new InvalidOperationException("Block triggers are only valid during an active lockdown.");
        }

        _timerEngine.ResetDeepFocus();
        State = SessionState.BlockedOverlay;

        var blockEvent = new BlockEvent(
            Reason: reason,
            Target: string.IsNullOrWhiteSpace(target) ? "unknown" : target.Trim(),
            OccurredAt: _utcNow(),
            Headline: RoastMessages.Headline,
            SubMessage: RoastMessages.SubMessage,
            RoastMessage: RoastMessages.Next(),
            DeepFocusWasReset: true);

        LastBlockEvent = blockEvent;
        DistractionBlocked?.Invoke(this, blockEvent);
        RaiseStateChanged();
        return blockEvent;
    }

    public void ReturnToLockedSession()
    {
        if (State != SessionState.BlockedOverlay)
        {
            return;
        }

        State = _timerEngine.IsCustomTimerExpired()
            ? SessionState.Completed
            : SessionState.ActiveLocked;

        if (State == SessionState.Completed)
        {
            _timerEngine.Stop();
        }

        RaiseStateChanged();
    }

    public FocusSnapshot Tick()
    {
        if (IsConfigurationLocked && _timerEngine.IsCustomTimerExpired())
        {
            _timerEngine.Stop();
            State = SessionState.Completed;
            RaiseStateChanged();
        }

        return _timerEngine.CaptureSnapshot(State);
    }

    /// <summary>
    /// Attempts to end the active lockdown session according to anti-bypass policy.
    /// </summary>
    public bool TryEndSession(bool confirmedHighFriction, out string denialReason)
    {
        if (State == SessionState.Idle || State == SessionState.Completed)
        {
            State = SessionState.Idle;
            denialReason = string.Empty;
            RaiseStateChanged();
            return true;
        }

        if (_timerEngine.Mode == SessionMode.CustomTimer)
        {
            if (!_timerEngine.IsCustomTimerExpired())
            {
                denialReason = "Custom Timer mode cannot be exited until the countdown reaches 00:00.";
                return false;
            }

            _timerEngine.Stop();
            State = SessionState.Completed;
            denialReason = string.Empty;
            RaiseStateChanged();
            return true;
        }

        if (!confirmedHighFriction)
        {
            denialReason = "Strict Stopwatch mode requires high-friction confirmation to unlock.";
            return false;
        }

        _timerEngine.Stop();
        State = SessionState.Idle;
        denialReason = string.Empty;
        RaiseStateChanged();
        return true;
    }

    public void AcknowledgeCompletion()
    {
        if (State == SessionState.Completed)
        {
            State = SessionState.Idle;
            LastBlockEvent = null;
            RaiseStateChanged();
        }
    }

    public FocusSnapshot CaptureSnapshot() => _timerEngine.CaptureSnapshot(State);

    private void RaiseStateChanged() => StateChanged?.Invoke(this, CaptureSnapshot());
}
