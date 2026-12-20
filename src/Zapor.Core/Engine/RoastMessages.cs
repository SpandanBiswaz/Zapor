namespace Zapor.Core.Engine;

/// <summary>
/// Canonical copy displayed on the fullscreen BLOCKED! overlay and fallback pages.
/// </summary>
public static class RoastMessages
{
    public const string Headline = "BLOCKED!";
    public const string SubMessage = "Spandan thinks it's bad to be distracted";

    public static IReadOnlyList<string> RotatingRoasts { get; } =
    [
        "Spandan is watching your Deep Focus timer burn to 00:00...",
        "Nice try. Spandan wrote this bolt to stay locked.",
        "Go back to studying before Spandan resets your streak again."
    ];

    private static int _cursor;

    public static string Next()
    {
        var index = Interlocked.Increment(ref _cursor) - 1;
        return RotatingRoasts[Math.Abs(index) % RotatingRoasts.Count];
    }

    public static string At(int index)
    {
        if (RotatingRoasts.Count == 0)
        {
            return SubMessage;
        }

        return RotatingRoasts[Math.Abs(index) % RotatingRoasts.Count];
    }
}
