namespace Zapor.Core.Models;

/// <summary>
/// Immutable snapshot consumed by the desktop UI and IPC status reporters.
/// </summary>
public sealed record FocusSnapshot(
    SessionState State,
    SessionMode Mode,
    TimeSpan CurrentFocusTime,
    TimeSpan DeepFocusTime,
    TimeSpan BestDeepFocus,
    int SlipUpCount,
    bool IsConfigReadOnly,
    bool CanEndSession,
    DateTimeOffset CapturedAt)
{
    public string FormattedCurrentFocus => FormatTimer(CurrentFocusTime);
    public string FormattedDeepFocus => FormatTimer(DeepFocusTime);

    public static string FormatTimer(TimeSpan span)
    {
        if (span < TimeSpan.Zero)
        {
            span = TimeSpan.Zero;
        }

        return span.TotalHours >= 1
            ? $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}"
            : $"{span.Minutes:00}:{span.Seconds:00}";
    }
}
