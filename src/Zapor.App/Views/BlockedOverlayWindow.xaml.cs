using System.Windows;
using System.Windows.Threading;
using Zapor.Core.Engine;
using Zapor.Core.Models;

namespace Zapor.App.Views;

public partial class BlockedOverlayWindow : Window
{
    private readonly DispatcherTimer _roastTimer;
    private int _roastIndex;

    public BlockedOverlayWindow(BlockEvent blockEvent)
    {
        InitializeComponent();
        UpdateBlockEvent(blockEvent);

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
    }

    public void UpdateBlockEvent(BlockEvent blockEvent)
    {
        HeadlineText.Text = RoastMessages.Headline;
        SubMessageText.Text = RoastMessages.SubMessage;
        TargetStatusText.Text = $"Blocked: {blockEvent.Target} — Deep Focus Timer reset to 00:00";
        RoastMessageText.Text = blockEvent.RoastMessage;
    }

    protected override void OnClosed(EventArgs e)
    {
        _roastTimer.Stop();
        base.OnClosed(e);
    }

    private void OnReturnClicked(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
