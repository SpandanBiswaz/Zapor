using System.Windows;
using System.Windows.Controls;

namespace Zapor.App.Views;

/// <summary>
/// High-friction confirmation dialog skeleton for ending Strict Stopwatch mode.
/// </summary>
public partial class StrictStopDialog : Window
{
    public const string RequiredPhrase = "I AM CHOOSING TO BREAK MY FOCUS";

    public StrictStopDialog()
    {
        InitializeComponent();
    }

    public bool IsConfirmed { get; private set; }

    private void OnConfirmationTextChanged(object sender, TextChangedEventArgs e)
    {
        ConfirmUnlockButton.IsEnabled = string.Equals(
            ConfirmationBox.Text.Trim(),
            RequiredPhrase,
            StringComparison.Ordinal);
    }

    private void OnConfirmClicked(object sender, RoutedEventArgs e)
    {
        IsConfirmed = string.Equals(
            ConfirmationBox.Text.Trim(),
            RequiredPhrase,
            StringComparison.Ordinal);
        DialogResult = IsConfirmed;
    }
}
