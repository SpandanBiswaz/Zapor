using System.ComponentModel;
using System.Windows;
using Zapor.App.ViewModels;
using Zapor.Core.Models;

namespace Zapor.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private BlockedOverlayWindow? _blockedOverlay;
    private bool _wasFullscreenLocked;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        _viewModel.DistractionBlocked += OnDistractionBlocked;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_viewModel.IsLocked)
        {
            if (_viewModel.IsCustomTimerSelected)
            {
                // Custom Timer cannot be exited until 00:00.
                e.Cancel = true;
                _viewModel.TryEndSession(confirmedHighFriction: false, out _);
                return;
            }

            // Strict Stopwatch requires high-friction confirmation before closing.
            var dialog = new StrictStopDialog { Owner = this };
            var confirmed = dialog.ShowDialog() == true && dialog.IsConfirmed;
            if (!_viewModel.TryEndSession(confirmed, out _))
            {
                e.Cancel = true;
                return;
            }
        }

        _blockedOverlay?.Close();
        base.OnClosing(e);
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);

        if (!_viewModel.IsLocked)
        {
            _wasFullscreenLocked = WindowState == WindowState.Maximized;
            return;
        }

        if (WindowState == WindowState.Minimized)
        {
            _viewModel.TriggerDistractionBlock(BlockReason.LockedWindowMinimized, "Zapor.App");
            return;
        }

        if (_wasFullscreenLocked && WindowState == WindowState.Normal)
        {
            _viewModel.TriggerDistractionBlock(BlockReason.LockedWindowExitedFullscreen, "Zapor.App");
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        // Stub hook: in Phase 1, Zapor.Watcher resolves the exact foreground process name
        // via IPC so switching to an allowlisted study app (e.g. Kazhdyy, VS Code) is permitted
        // while every non-allowed app triggers BLOCKED! immediately.
        if (_viewModel.IsLocked && _blockedOverlay is null)
        {
            // Intentionally left non-destructive in the scaffold until Zapor.Watcher IPC is wired.
        }
    }

    private void OnDistractionBlocked(object? sender, BlockEvent blockEvent)
    {
        Dispatcher.Invoke(() =>
        {
            if (_blockedOverlay is not null)
            {
                _blockedOverlay.UpdateBlockEvent(blockEvent);
                _blockedOverlay.Activate();
                return;
            }

            _blockedOverlay = new BlockedOverlayWindow(blockEvent);
            _blockedOverlay.Closed += (_, _) =>
            {
                _blockedOverlay = null;
                _viewModel.ReturnFromBlockedOverlay();
            };
            _blockedOverlay.Show();
            _blockedOverlay.Activate();
        });
    }
}
