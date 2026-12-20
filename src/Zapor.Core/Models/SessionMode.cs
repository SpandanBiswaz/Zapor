namespace Zapor.Core.Models;

/// <summary>
/// Lockdown timer operating modes.
/// </summary>
public enum SessionMode
{
    /// <summary>
    /// Counts down from a user-defined duration. Cannot be exited until 00:00.
    /// </summary>
    CustomTimer = 0,

    /// <summary>
    /// Counts up indefinitely. Requires high-friction confirmation to stop.
    /// </summary>
    StrictStopwatch = 1
}

/// <summary>
/// High-level lifecycle states for an active Zapor lockdown session.
/// </summary>
public enum SessionState
{
    Idle = 0,
    ActiveLocked = 1,
    BlockedOverlay = 2,
    Completed = 3
}

/// <summary>
/// Trigger reason that raised the fullscreen BLOCKED! overlay and reset Deep Focus Time.
/// </summary>
public enum BlockReason
{
    DisallowedAppSwitched = 0,
    DisallowedAppLaunched = 1,
    LockedWindowMinimized = 2,
    LockedWindowExitedFullscreen = 3,
    DisallowedDomainVisited = 4
}
