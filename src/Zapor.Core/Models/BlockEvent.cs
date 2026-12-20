namespace Zapor.Core.Models;

/// <summary>
/// Details describing a distraction violation that triggered the BLOCKED! overlay.
/// </summary>
public sealed record BlockEvent(
    BlockReason Reason,
    string Target,
    DateTimeOffset OccurredAt,
    string Headline,
    string SubMessage,
    string RoastMessage,
    bool DeepFocusWasReset);
