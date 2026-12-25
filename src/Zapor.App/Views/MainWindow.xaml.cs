using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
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
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public void EmergencyCleanup()
    {
        _blockedOverlay?.ForceClose();
        _viewModel.Dispose();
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
            if (!TryConfirmStrictStop())
            {
                e.Cancel = true;
                return;
            }
        }

        _blockedOverlay?.ForceClose();
        _viewModel.Dispose();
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

        if (_viewModel.IsOverlayActive)
        {
            return;
        }

        if (WindowState == WindowState.Minimized)
        {
            _viewModel.TriggerDistractionBlock(BlockReason.LockedWindowMinimized, "Minimized locked window (Zapor.App)");
            return;
        }

        if (_viewModel.EnforceFullscreenOnLockedWindow && _wasFullscreenLocked && WindowState == WindowState.Normal)
        {
            _viewModel.TriggerDistractionBlock(BlockReason.LockedWindowExitedFullscreen, "Exited fullscreen (Zapor.App)");
        }
    }

    private void OnBrowseAppClicked(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.IsConfigEditable)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Select an allowed Windows application",
            Filter = "Applications (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            _viewModel.AddAppFromExecutablePath(dialog.FileName);
        }
    }

    private void OnNewAppKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.AddAppCommand.CanExecute(null))
        {
            _viewModel.AddAppCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnNewDomainKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.AddDomainCommand.CanExecute(null))
        {
            _viewModel.AddDomainCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnStrictStopClicked(object sender, RoutedEventArgs e)
    {
        TryConfirmStrictStop();
    }

    private bool TryConfirmStrictStop()
    {
        var dialog = new StrictStopDialog { Owner = this };
        var confirmed = dialog.ShowDialog() == true && dialog.IsConfirmed;
        return _viewModel.TryEndSession(confirmed, out _);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentState) &&
            _viewModel.CurrentState == SessionState.Completed &&
            _blockedOverlay is not null)
        {
            Dispatcher.Invoke(() =>
            {
                _blockedOverlay?.ForceClose();
                _blockedOverlay = null;
                _viewModel.IsOverlayActive = false;
            });
        }
    }

    private void OnDistractionBlocked(object? sender, BlockEvent blockEvent)
    {
        Dispatcher.Invoke(() =>
        {
            var lastAllowed = _viewModel.LastAllowedProcessName;

            if (_blockedOverlay is not null)
            {
                _blockedOverlay.UpdateBlockEvent(blockEvent, lastAllowed);
                _blockedOverlay.Activate();
                return;
            }

            _viewModel.IsOverlayActive = true;
            _blockedOverlay = new BlockedOverlayWindow(blockEvent, lastAllowed);
            _blockedOverlay.Closed += (_, _) =>
            {
                var returnToApp = _blockedOverlay?.ReturnToAllowedAppRequested == true;
                _blockedOverlay = null;
                _viewModel.ReturnFromBlockedOverlay();

                if (returnToApp && _viewModel.TryReturnToAllowedApp())
                {
                    return;
                }

                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }

                Show();
                Activate();
            };

            _blockedOverlay.Show();
            _blockedOverlay.Activate();
        });
    }
}
