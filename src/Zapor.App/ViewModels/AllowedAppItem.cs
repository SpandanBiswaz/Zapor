using System.Windows.Media;
using Zapor.Core.Models;

namespace Zapor.App.ViewModels;

/// <summary>
/// Rich UI item representing an allowlisted desktop app with its real extracted Windows icon.
/// </summary>
public sealed class AllowedAppItem
{
    public required string DisplayName { get; init; }
    public required string ProcessName { get; init; }
    public string? ExecutablePath { get; init; }
    public ImageSource? Icon { get; init; }

    public bool HasIcon => Icon is not null;
    public bool ShowFallbackGlyph => Icon is null;
    public string ProcessSubtitle => $"{ProcessName}.exe";
    public string InitialGlyph => string.IsNullOrWhiteSpace(DisplayName) ? "?" : DisplayName.Trim()[..1].ToUpperInvariant();

    public AllowedAppEntry ToEntry() => new()
    {
        DisplayName = DisplayName,
        ProcessName = ProcessName,
        ExecutablePath = ExecutablePath
    };
}
