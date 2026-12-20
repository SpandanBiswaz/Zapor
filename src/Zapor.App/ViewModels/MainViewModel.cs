using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using Zapor.Core.Engine;
using Zapor.Core.Models;
using Zapor.Core.Sync;
using Zapor.Network.Contracts;
using Zapor.Network.Services;

namespace Zapor.App.ViewModels;

/// <summary>
/// Minimal view model connecting Zapor.Core's dual-timer engine and state machine
/// to the Kazhdyy-themed dashboard and fullscreen BLOCKED! overlay.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly DualTimerEngine _timerEngine = new();
    private readonly SessionStateMachine _stateMachine;
    private readonly IFirebaseSyncService _syncService = new FirebaseSyncStub();
    private readonly ILocalRedirectServer _redirectServer = new LocalRedirectServerStub();
    private readonly DispatcherTimer _tickTimer;

    private SessionMode _selectedMode = SessionMode.CustomTimer;
    private int _customMinutes = 60;
    private string _newAppInput = string.Empty;
    private string _newDomainInput = string.Empty;
    private string _currentFocusDisplay = "60:00";
    private string _deepFocusDisplay = "00:00";
    private string _statusMessage = "Ready — default-deny allowlist armed";
    private int _slipUpCount;

    public MainViewModel()
    {
        _stateMachine = new SessionStateMachine(_timerEngine);
        _stateMachine.StateChanged += (_, snapshot) => ApplySnapshot(snapshot);
        _stateMachine.DistractionBlocked += (_, blockEvent) => DistractionBlocked?.Invoke(this, blockEvent);

        var defaults = AllowlistConfig.CreateDefault();
        foreach (var app in defaults.AllowedApps)
        {
            AllowedApps.Add($"{app.DisplayName} ({app.ProcessName})");
        }

        foreach (var domain in defaults.AllowedDomains)
        {
            AllowedDomains.Add(domain);
        }

        AddAppCommand = new RelayCommand(_ => AddApp(), _ => IsConfigEditable);
        AddDomainCommand = new RelayCommand(_ => AddDomain(), _ => IsConfigEditable);
        StartLockdownCommand = new RelayCommand(_ => StartLockdown(), _ => !IsLocked);

        _tickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _tickTimer.Tick += (_, _) => ApplySnapshot(_stateMachine.Tick());
        _tickTimer.Start();

        _redirectServer.DomainBlocked += (_, domain) =>
        {
            if (_stateMachine.IsConfigurationLocked)
            {
                _stateMachine.TriggerBlock(BlockReason.DisallowedDomainVisited, domain);
            }
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<BlockEvent>? DistractionBlocked;

    public ObservableCollection<string> AllowedApps { get; } = [];
    public ObservableCollection<string> AllowedDomains { get; } = [];

    public RelayCommand AddAppCommand { get; }
    public RelayCommand AddDomainCommand { get; }
    public RelayCommand StartLockdownCommand { get; }

    public SessionState CurrentState => _stateMachine.State;
    public bool IsLocked => _stateMachine.IsConfigurationLocked;
    public bool IsConfigEditable => !_stateMachine.IsConfigurationLocked;

    public SessionMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (IsLocked || _selectedMode == value)
            {
                return;
            }

            _selectedMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCustomTimerSelected));
            OnPropertyChanged(nameof(IsStrictStopwatchSelected));
            CurrentFocusDisplay = value == SessionMode.CustomTimer
                ? FocusSnapshot.FormatTimer(TimeSpan.FromMinutes(Math.Max(1, _customMinutes)))
                : "00:00";
        }
    }

    public bool IsCustomTimerSelected
    {
        get => _selectedMode == SessionMode.CustomTimer;
        set { if (value) SelectedMode = SessionMode.CustomTimer; }
    }

    public bool IsStrictStopwatchSelected
    {
        get => _selectedMode == SessionMode.StrictStopwatch;
        set { if (value) SelectedMode = SessionMode.StrictStopwatch; }
    }

    public int CustomMinutes
    {
        get => _customMinutes;
        set
        {
            if (IsLocked)
            {
                return;
            }

            _customMinutes = Math.Clamp(value, 1, 720);
            OnPropertyChanged();
            if (_selectedMode == SessionMode.CustomTimer)
            {
                CurrentFocusDisplay = FocusSnapshot.FormatTimer(TimeSpan.FromMinutes(_customMinutes));
            }
        }
    }

    public string NewAppInput
    {
        get => _newAppInput;
        set { _newAppInput = value; OnPropertyChanged(); }
    }

    public string NewDomainInput
    {
        get => _newDomainInput;
        set { _newDomainInput = value; OnPropertyChanged(); }
    }

    public string CurrentFocusDisplay
    {
        get => _currentFocusDisplay;
        private set { _currentFocusDisplay = value; OnPropertyChanged(); }
    }

    public string DeepFocusDisplay
    {
        get => _deepFocusDisplay;
        private set { _deepFocusDisplay = value; OnPropertyChanged(); }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set { _statusMessage = value; OnPropertyChanged(); }
    }

    public int SlipUpCount
    {
        get => _slipUpCount;
        private set { _slipUpCount = value; OnPropertyChanged(); }
    }

    public void StartLockdown()
    {
        if (IsLocked)
        {
            return;
        }

        TimeSpan? duration = _selectedMode == SessionMode.CustomTimer
            ? TimeSpan.FromMinutes(Math.Max(1, _customMinutes))
            : null;

        _stateMachine.StartLockdown(_selectedMode, duration);
        _ = _redirectServer.StartAsync();
        _ = _syncService.PushActiveLockStateAsync("local-placeholder", _timerEngine.ToActiveLockState());

        StatusMessage = _selectedMode == SessionMode.CustomTimer
            ? "LOCKED — Custom Timer active (cannot exit before 00:00)"
            : "LOCKED — Strict Stopwatch active (high-friction stop required)";
    }

    public void TriggerDistractionBlock(BlockReason reason, string target)
    {
        if (_stateMachine.IsConfigurationLocked)
        {
            _stateMachine.TriggerBlock(reason, target);
        }
    }

    public void ReturnFromBlockedOverlay()
    {
        _stateMachine.ReturnToLockedSession();
    }

    public bool TryEndSession(bool confirmedHighFriction, out string denialReason)
    {
        var ended = _stateMachine.TryEndSession(confirmedHighFriction, out denialReason);
        if (ended)
        {
            _ = _redirectServer.StopAsync();
            StatusMessage = "Session unlocked.";
        }
        else
        {
            StatusMessage = denialReason;
        }

        return ended;
    }

    private void AddApp()
    {
        if (IsLocked || string.IsNullOrWhiteSpace(NewAppInput))
        {
            return;
        }

        AllowedApps.Add(NewAppInput.Trim());
        NewAppInput = string.Empty;
    }

    private void AddDomain()
    {
        if (IsLocked || string.IsNullOrWhiteSpace(NewDomainInput))
        {
            return;
        }

        AllowedDomains.Add(NewDomainInput.Trim().ToLowerInvariant());
        NewDomainInput = string.Empty;
    }

    private void ApplySnapshot(FocusSnapshot snapshot)
    {
        CurrentFocusDisplay = snapshot.FormattedCurrentFocus;
        DeepFocusDisplay = snapshot.FormattedDeepFocus;
        SlipUpCount = snapshot.SlipUpCount;

        if (snapshot.State == SessionState.Completed)
        {
            StatusMessage = "Session complete — lockdown released at 00:00.";
            _ = _redirectServer.StopAsync();
        }

        OnPropertyChanged(nameof(CurrentState));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(IsConfigEditable));
        AddAppCommand.RaiseCanExecuteChanged();
        AddDomainCommand.RaiseCanExecuteChanged();
        StartLockdownCommand.RaiseCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
