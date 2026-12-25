using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using Zapor.App.Services;
using Zapor.Core.Engine;
using Zapor.Core.Models;
using Zapor.Core.Sync;
using Zapor.Network.Services;
using Zapor.Watcher.Services;

namespace Zapor.App.ViewModels;

/// <summary>
/// Full WPF view model connecting Zapor.Core's dual-timer engine and state machine,
/// local JSON persistence (%AppData%\Zapor\config.json), Named Pipe IPC (ZaporLockPipe),
/// Zapor.Watcher Win32 enforcement engine, and Zapor.Network loopback redirector + hosts guard.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly DualTimerEngine _timerEngine = new();
    private readonly SessionStateMachine _stateMachine;
    private readonly IFirebaseSyncService _syncService = new FirebaseSyncStub();
    private readonly LocalStateStore _stateStore = new();
    private readonly LocalRedirectServer _redirectServer = new();
    private readonly HostsFileGuard _hostsGuard = new();
    private readonly Win32ProcessMonitor _processMonitor = new();
    private readonly NamedPipeIpcNotifier _ipcNotifier = new();
    private readonly NamedPipeIpcServer _ipcServer;
    private readonly WindowWatcherEngine _watcherEngine;
    private readonly DispatcherTimer _tickTimer;
    private readonly ZaporConfig _config;

    private SessionMode _selectedMode;
    private int _customMinutes;
    private bool _enforceFullscreenOnLockedWindow;
    private string _newAppInput = string.Empty;
    private string _newDomainInput = string.Empty;
    private string? _selectedApp;
    private string? _selectedDomain;
    private string _currentFocusDisplay = "60:00";
    private string _deepFocusDisplay = "00:00";
    private string _bestDeepFocusDisplay = "00:00";
    private string _statusMessage = "Ready — default-deny allowlist armed";
    private string _hostsStatusText;
    private int _slipUpCount;
    private bool _isOverlayActive;
    private bool _hostsAppliedForCurrentSession;
    private bool _disposed;

    public MainViewModel()
    {
        _config = _stateStore.Load();
        _selectedMode = _config.LastMode;
        _customMinutes = Math.Clamp(_config.LastCustomMinutes, 1, 720);
        _enforceFullscreenOnLockedWindow = _config.EnforceFullscreenOnLockedWindow;

        _stateMachine = new SessionStateMachine(_timerEngine);
        _stateMachine.StateChanged += (_, snapshot) => RunOnUiThread(() => ApplySnapshot(snapshot));
        _stateMachine.DistractionBlocked += (_, blockEvent) => RunOnUiThread(() =>
        {
            RecordSlipUp();
            DistractionBlocked?.Invoke(this, blockEvent);
        });

        _ipcServer = new NamedPipeIpcServer(() => _timerEngine.ToActiveLockState());
        _ipcServer.BlockReceived += (_, payload) => RunOnUiThread(() =>
        {
            TriggerDistractionBlock(payload.Reason, payload.Target);
        });

        _watcherEngine = new WindowWatcherEngine(
            _processMonitor,
            _ipcNotifier,
            BuildAllowlistConfig,
            () => _stateMachine.IsConfigurationLocked,
            () => _enforceFullscreenOnLockedWindow,
            () => _isOverlayActive);

        foreach (var app in _config.Allowlist.AllowedApps)
        {
            AllowedApps.Add(FormatAppEntry(app));
        }

        foreach (var domain in _config.Allowlist.AllowedDomains)
        {
            AllowedDomains.Add(domain);
        }

        _bestDeepFocusDisplay = FocusSnapshot.FormatTimer(TimeSpan.FromSeconds(_config.Records.BestDeepFocusSeconds));
        _currentFocusDisplay = _selectedMode == SessionMode.CustomTimer
            ? FocusSnapshot.FormatTimer(TimeSpan.FromMinutes(_customMinutes))
            : "00:00";

        _hostsStatusText = _hostsGuard.IsElevated
            ? "Admin active — hosts-file blocking armed"
            : "Standard mode — run as Admin for hosts-file blocking";

        AddAppCommand = new RelayCommand(_ => AddApp(), _ => IsConfigEditable);
        RemoveAppCommand = new RelayCommand(_ => RemoveSelectedApp(), _ => IsConfigEditable && !string.IsNullOrEmpty(SelectedApp));
        AddDomainCommand = new RelayCommand(_ => AddDomain(), _ => IsConfigEditable);
        RemoveDomainCommand = new RelayCommand(_ => RemoveSelectedDomain(), _ => IsConfigEditable && !string.IsNullOrEmpty(SelectedDomain));
        StartLockdownCommand = new RelayCommand(_ => StartLockdown(), _ => !IsLocked);

        _tickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _tickTimer.Tick += (_, _) => ApplySnapshot(_stateMachine.Tick());
        _tickTimer.Start();

        _redirectServer.DomainBlocked += (_, domain) =>
        {
            _ = _ipcNotifier.NotifyBlockedAsync(BlockReason.DisallowedDomainVisited, domain);
        };

        // Start IPC listener immediately and recover any orphaned hosts backup from a prior crash.
        _ipcServer.Start();
        _ = _hostsGuard.RecoverOrphanedBackupIfNeededAsync(HostsFileGuard.DefaultBackupPath);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<BlockEvent>? DistractionBlocked;

    public ObservableCollection<string> AllowedApps { get; } = [];
    public ObservableCollection<string> AllowedDomains { get; } = [];

    public RelayCommand AddAppCommand { get; }
    public RelayCommand RemoveAppCommand { get; }
    public RelayCommand AddDomainCommand { get; }
    public RelayCommand RemoveDomainCommand { get; }
    public RelayCommand StartLockdownCommand { get; }

    public SessionState CurrentState => _stateMachine.State;
    public bool IsLocked => _stateMachine.IsConfigurationLocked;
    public bool IsConfigEditable => !_stateMachine.IsConfigurationLocked;
    public bool IsStrictStopwatchActive => IsLocked && _selectedMode == SessionMode.StrictStopwatch;
    public bool IsElevated => _hostsGuard.IsElevated;

    public bool IsOverlayActive
    {
        get => _isOverlayActive;
        set => _isOverlayActive = value;
    }

    public string? SelectedApp
    {
        get => _selectedApp;
        set
        {
            _selectedApp = value;
            OnPropertyChanged();
            RemoveAppCommand.RaiseCanExecuteChanged();
        }
    }

    public string? SelectedDomain
    {
        get => _selectedDomain;
        set
        {
            _selectedDomain = value;
            OnPropertyChanged();
            RemoveDomainCommand.RaiseCanExecuteChanged();
        }
    }

    public bool EnforceFullscreenOnLockedWindow
    {
        get => _enforceFullscreenOnLockedWindow;
        set
        {
            if (IsLocked || _enforceFullscreenOnLockedWindow == value)
            {
                return;
            }

            _enforceFullscreenOnLockedWindow = value;
            _config.EnforceFullscreenOnLockedWindow = value;
            _stateStore.Save(_config);
            OnPropertyChanged();
        }
    }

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
            _config.LastMode = value;
            _stateStore.Save(_config);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsCustomTimerSelected));
            OnPropertyChanged(nameof(IsStrictStopwatchSelected));
            OnPropertyChanged(nameof(IsStrictStopwatchActive));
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
            _config.LastCustomMinutes = _customMinutes;
            _stateStore.Save(_config);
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

    public string BestDeepFocusDisplay
    {
        get => _bestDeepFocusDisplay;
        private set { _bestDeepFocusDisplay = value; OnPropertyChanged(); }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set { _statusMessage = value; OnPropertyChanged(); }
    }

    public string HostsStatusText
    {
        get => _hostsStatusText;
        private set { _hostsStatusText = value; OnPropertyChanged(); }
    }

    public int SlipUpCount
    {
        get => _slipUpCount;
        private set { _slipUpCount = value; OnPropertyChanged(); }
    }

    public string LastAllowedProcessName => _watcherEngine.LastAllowedProcessName;

    public bool TryReturnToAllowedApp() => _watcherEngine.TryReturnToLastAllowedApp();

    public void StartLockdown()
    {
        if (IsLocked)
        {
            return;
        }

        PersistCurrentConfig();

        TimeSpan? duration = _selectedMode == SessionMode.CustomTimer
            ? TimeSpan.FromMinutes(Math.Max(1, _customMinutes))
            : null;

        _stateMachine.StartLockdown(_selectedMode, duration);
        _ipcServer.Start();
        _watcherEngine.Start();
        _ = StartNetworkProtectionAsync();
        _ = _syncService.PushActiveLockStateAsync("local", _timerEngine.ToActiveLockState());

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
        _isOverlayActive = false;
        _stateMachine.ReturnToLockedSession();
    }

    public bool TryEndSession(bool confirmedHighFriction, out string denialReason)
    {
        var wasLocked = IsLocked;
        var currentFocus = _timerEngine.GetCurrentFocusTime();
        var bestDeep = _timerEngine.BestDeepFocus;
        var currentDeep = _timerEngine.GetDeepFocusTime();
        if (currentDeep > bestDeep)
        {
            bestDeep = currentDeep;
        }

        var ended = _stateMachine.TryEndSession(confirmedHighFriction, out denialReason);
        if (ended)
        {
            if (wasLocked)
            {
                RecordSessionEnded(currentFocus, bestDeep);
            }

            _ = StopProtectionAsync();
            StatusMessage = "Session unlocked.";
        }
        else
        {
            StatusMessage = denialReason;
        }

        return ended;
    }

    public void EmergencyRestoreHostsSync()
    {
        if (_hostsAppliedForCurrentSession)
        {
            _hostsGuard.RestoreSynchronously(HostsFileGuard.DefaultBackupPath);
            _hostsAppliedForCurrentSession = false;
        }
    }

    private async Task StartNetworkProtectionAsync()
    {
        try
        {
            await _redirectServer.StartAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            RunOnUiThread(() => HostsStatusText = $"Loopback warning: {ex.Message}");
        }

        if (!_hostsGuard.IsElevated)
        {
            RunOnUiThread(() => HostsStatusText = "Loopback active (127.0.0.1:47891) · Run as Admin for hosts blocking");
            return;
        }

        try
        {
            var allowlist = BuildAllowlistConfig();
            await _hostsGuard.BackupAsync(HostsFileGuard.DefaultBackupPath).ConfigureAwait(false);
            await _hostsGuard.ApplyLockdownPolicyAsync(allowlist).ConfigureAwait(false);
            _hostsAppliedForCurrentSession = true;
            RunOnUiThread(() => HostsStatusText = "Hosts guard & loopback (127.0.0.1:47891) active");
        }
        catch (Exception ex)
        {
            RunOnUiThread(() => HostsStatusText = $"Hosts guard skipped: {ex.Message}");
        }
    }

    private async Task StopProtectionAsync()
    {
        await _watcherEngine.StopAsync().ConfigureAwait(false);
        await _redirectServer.StopAsync().ConfigureAwait(false);

        if (_hostsAppliedForCurrentSession)
        {
            try
            {
                await _hostsGuard.RestoreAsync(HostsFileGuard.DefaultBackupPath).ConfigureAwait(false);
                _hostsAppliedForCurrentSession = false;
                RunOnUiThread(() => HostsStatusText = "Admin active — hosts file restored cleanly");
            }
            catch (Exception ex)
            {
                RunOnUiThread(() => HostsStatusText = $"Hosts restore warning: {ex.Message}");
            }
        }
        else
        {
            RunOnUiThread(() => HostsStatusText = _hostsGuard.IsElevated
                ? "Admin active — hosts-file blocking armed"
                : "Standard mode — run as Admin for hosts-file blocking");
        }
    }

    private void AddApp()
    {
        if (IsLocked || string.IsNullOrWhiteSpace(NewAppInput))
        {
            return;
        }

        var trimmed = NewAppInput.Trim();
        if (!AllowedApps.Any(existing => existing.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            AllowedApps.Add(trimmed);
            PersistCurrentConfig();
        }

        NewAppInput = string.Empty;
    }

    private void RemoveSelectedApp()
    {
        if (IsLocked || string.IsNullOrEmpty(SelectedApp))
        {
            return;
        }

        AllowedApps.Remove(SelectedApp);
        SelectedApp = null;
        PersistCurrentConfig();
    }

    private void AddDomain()
    {
        if (IsLocked || string.IsNullOrWhiteSpace(NewDomainInput))
        {
            return;
        }

        var matcher = new AllowlistDomainMatcher();
        var normalized = matcher.NormalizeHost(NewDomainInput);
        if (!string.IsNullOrWhiteSpace(normalized) &&
            !AllowedDomains.Any(existing => existing.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
        {
            AllowedDomains.Add(normalized);
            PersistCurrentConfig();
        }

        NewDomainInput = string.Empty;
    }

    private void RemoveSelectedDomain()
    {
        if (IsLocked || string.IsNullOrEmpty(SelectedDomain))
        {
            return;
        }

        AllowedDomains.Remove(SelectedDomain);
        SelectedDomain = null;
        PersistCurrentConfig();
    }

    private AllowlistConfig BuildAllowlistConfig()
    {
        var apps = new List<AllowedAppEntry>(AllowedApps.Count);
        foreach (var raw in AllowedApps)
        {
            var entry = ParseAppEntry(raw);
            if (entry is not null)
            {
                apps.Add(entry);
            }
        }

        return new AllowlistConfig
        {
            AllowedApps = apps,
            AllowedDomains = [.. AllowedDomains]
        };
    }

    private void PersistCurrentConfig()
    {
        _config.Allowlist = BuildAllowlistConfig();
        _config.EnforceFullscreenOnLockedWindow = _enforceFullscreenOnLockedWindow;
        _config.LastMode = _selectedMode;
        _config.LastCustomMinutes = _customMinutes;
        _stateStore.Save(_config);
    }

    private void RecordSlipUp()
    {
        _config.Records.TotalSlipUps++;
        var best = _timerEngine.BestDeepFocus.TotalSeconds;
        if (best > _config.Records.BestDeepFocusSeconds)
        {
            _config.Records.BestDeepFocusSeconds = best;
            BestDeepFocusDisplay = FocusSnapshot.FormatTimer(TimeSpan.FromSeconds(best));
        }

        _stateStore.Save(_config);
    }

    private void RecordSessionEnded(TimeSpan sessionDuration, TimeSpan bestDeepFocus)
    {
        _config.Records.CompletedSessions++;
        _config.Records.TotalFocusSeconds += Math.Max(0, sessionDuration.TotalSeconds);
        _config.Records.LastSessionAt = DateTimeOffset.UtcNow;
        if (bestDeepFocus.TotalSeconds > _config.Records.BestDeepFocusSeconds)
        {
            _config.Records.BestDeepFocusSeconds = bestDeepFocus.TotalSeconds;
            BestDeepFocusDisplay = FocusSnapshot.FormatTimer(bestDeepFocus);
        }

        _stateStore.Save(_config);
    }

    private static string FormatAppEntry(AllowedAppEntry entry)
    {
        if (string.Equals(entry.DisplayName, entry.ProcessName, StringComparison.OrdinalIgnoreCase))
        {
            return entry.ProcessName;
        }

        return $"{entry.DisplayName} ({entry.ProcessName})";
    }

    private static AllowedAppEntry? ParseAppEntry(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        var openParen = trimmed.LastIndexOf('(');
        var closeParen = trimmed.LastIndexOf(')');
        if (openParen > 0 && closeParen > openParen)
        {
            var display = trimmed[..openParen].Trim();
            var proc = trimmed[(openParen + 1)..closeParen].Trim();
            if (!string.IsNullOrWhiteSpace(proc))
            {
                return new AllowedAppEntry
                {
                    DisplayName = string.IsNullOrWhiteSpace(display) ? proc : display,
                    ProcessName = WindowsSystemAllowlist.NormalizeProcessName(proc)
                };
            }
        }

        var normalized = WindowsSystemAllowlist.NormalizeProcessName(trimmed);
        return new AllowedAppEntry
        {
            DisplayName = trimmed,
            ProcessName = normalized
        };
    }

    private void ApplySnapshot(FocusSnapshot snapshot)
    {
        CurrentFocusDisplay = snapshot.FormattedCurrentFocus;
        DeepFocusDisplay = snapshot.FormattedDeepFocus;
        SlipUpCount = snapshot.SlipUpCount;

        if (snapshot.BestDeepFocus.TotalSeconds > _config.Records.BestDeepFocusSeconds)
        {
            BestDeepFocusDisplay = FocusSnapshot.FormatTimer(snapshot.BestDeepFocus);
        }

        if (snapshot.State == SessionState.Completed)
        {
            var wasHosting = _watcherEngine.IsRunning || _redirectServer.IsRunning || _hostsAppliedForCurrentSession;
            StatusMessage = "Session complete — lockdown released at 00:00.";
            if (wasHosting)
            {
                RecordSessionEnded(TimeSpan.FromMinutes(_customMinutes), snapshot.BestDeepFocus);
                _ = StopProtectionAsync();
            }
        }

        OnPropertyChanged(nameof(CurrentState));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(IsConfigEditable));
        OnPropertyChanged(nameof(IsStrictStopwatchActive));
        AddAppCommand.RaiseCanExecuteChanged();
        RemoveAppCommand.RaiseCanExecuteChanged();
        AddDomainCommand.RaiseCanExecuteChanged();
        RemoveDomainCommand.RaiseCanExecuteChanged();
        StartLockdownCommand.RaiseCanExecuteChanged();
    }

    private static void RunOnUiThread(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tickTimer.Stop();
        EmergencyRestoreHostsSync();
        _watcherEngine.Dispose();
        _redirectServer.Dispose();
        _ipcServer.Dispose();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
