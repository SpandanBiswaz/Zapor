using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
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
/// Zapor.Watcher Win32 enforcement engine, Zapor.Network loopback redirector + hosts guard,
/// and strict default-deny BrowserPolicyGuard (Chrome, Edge, Brave).
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly DualTimerEngine _timerEngine = new();
    private readonly SessionStateMachine _stateMachine;
    private readonly IFirebaseSyncService _syncService = new FirebaseSyncStub();
    private readonly LocalStateStore _stateStore = new();
    private readonly LocalRedirectServer _redirectServer = new();
    private readonly HostsFileGuard _hostsGuard = new();
    private readonly BrowserPolicyGuard _browserPolicyGuard = new();
    private readonly Win32ProcessMonitor _processMonitor = new();
    private readonly NamedPipeIpcNotifier _ipcNotifier = new();
    private readonly NamedPipeIpcServer _ipcServer;
    private readonly WindowWatcherEngine _watcherEngine;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _deepFocusFlashTimer;
    private readonly ZaporConfig _config;

    private SessionMode _selectedMode;
    private int _customMinutes;
    private bool _enforceFullscreenOnLockedWindow;
    private string _newAppInput = string.Empty;
    private string _newDomainInput = string.Empty;
    private string _currentFocusDisplay = "60:00";
    private string _deepFocusDisplay = "00:00";
    private string _bestDeepFocusDisplay = "00:00";
    private string _statusMessage = "Ready to lock down";
    private string _browserPolicyStatusText;
    private bool _isBrowserPolicyArmed;
    private bool _isDeepFocusFlashing;
    private int _slipUpCount;
    private bool _isOverlayActive;
    private bool _hostsAppliedForCurrentSession;
    private bool _browserPolicyAppliedForCurrentSession;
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
            TriggerDeepFocusRedFlash();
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
            AllowedApps.Add(BuildAppItem(app));
        }

        foreach (var domain in _config.Allowlist.AllowedDomains)
        {
            AllowedDomains.Add(domain);
        }

        _bestDeepFocusDisplay = FocusSnapshot.FormatTimer(TimeSpan.FromSeconds(_config.Records.BestDeepFocusSeconds));
        _currentFocusDisplay = _selectedMode == SessionMode.CustomTimer
            ? FocusSnapshot.FormatTimer(TimeSpan.FromMinutes(_customMinutes))
            : "00:00";

        _browserPolicyStatusText = _hostsGuard.IsElevated
            ? "Strict Browser Policy ready (HKLM · Chrome, Edge, Brave + hosts guard)"
            : "Strict Browser Policy ready (HKCU · Chrome, Edge, Brave)";

        AddAppCommand = new RelayCommand(_ => AddApp(), _ => IsConfigEditable);
        RemoveAppCommand = new RelayCommand(param =>
        {
            if (param is AllowedAppItem item)
            {
                RemoveAppItem(item);
            }
        }, _ => IsConfigEditable);
        AddDomainCommand = new RelayCommand(_ => AddDomain(), _ => IsConfigEditable);
        RemoveDomainCommand = new RelayCommand(param =>
        {
            if (param is string domain)
            {
                RemoveDomain(domain);
            }
        }, _ => IsConfigEditable);
        SetPresetMinutesCommand = new RelayCommand(param =>
        {
            if (param is string text && int.TryParse(text, out var mins))
            {
                CustomMinutes = mins;
            }
            else if (param is int m)
            {
                CustomMinutes = m;
            }
        }, _ => IsConfigEditable && IsCustomTimerSelected);
        StartLockdownCommand = new RelayCommand(_ => StartLockdown(), _ => !IsLocked);

        _tickTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _tickTimer.Tick += (_, _) => ApplySnapshot(_stateMachine.Tick());
        _tickTimer.Start();

        _deepFocusFlashTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.5)
        };
        _deepFocusFlashTimer.Tick += (_, _) =>
        {
            _deepFocusFlashTimer.Stop();
            IsDeepFocusFlashing = false;
        };

        _redirectServer.DomainBlocked += (_, domain) =>
        {
            _ = _ipcNotifier.NotifyBlockedAsync(BlockReason.DisallowedDomainVisited, domain);
        };

        // Start IPC listener immediately and recover any orphaned hosts/policy backups from an unclean exit.
        _ipcServer.Start();
        _ = RecoverOrphanedProtectionBackupsAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<BlockEvent>? DistractionBlocked;

    public ObservableCollection<AllowedAppItem> AllowedApps { get; } = [];
    public ObservableCollection<string> AllowedDomains { get; } = [];

    public RelayCommand AddAppCommand { get; }
    public RelayCommand RemoveAppCommand { get; }
    public RelayCommand AddDomainCommand { get; }
    public RelayCommand RemoveDomainCommand { get; }
    public RelayCommand SetPresetMinutesCommand { get; }
    public RelayCommand StartLockdownCommand { get; }

    public SessionState CurrentState => _stateMachine.State;
    public bool IsLocked => _stateMachine.IsConfigurationLocked;
    public bool IsConfigEditable => !_stateMachine.IsConfigurationLocked;
    public bool IsStrictStopwatchActive => IsLocked && _selectedMode == SessionMode.StrictStopwatch;
    public bool IsElevated => _hostsGuard.IsElevated;

    public string ElevationBadgeText => IsElevated ? "ADMIN" : "STANDARD";

    public string SessionStateBadgeText => CurrentState switch
    {
        SessionState.BlockedOverlay => "BLOCKED",
        SessionState.ActiveLocked => "LOCKED",
        SessionState.Completed => "DONE",
        _ => "IDLE"
    };

    public int AllowedAppsCount => AllowedApps.Count;
    public int AllowedDomainsCount => AllowedDomains.Count;

    public bool IsBrowserPolicyArmed
    {
        get => _isBrowserPolicyArmed;
        private set
        {
            _isBrowserPolicyArmed = value;
            OnPropertyChanged();
        }
    }

    public bool IsDeepFocusFlashing
    {
        get => _isDeepFocusFlashing;
        private set
        {
            _isDeepFocusFlashing = value;
            OnPropertyChanged();
        }
    }

    public bool IsOverlayActive
    {
        get => _isOverlayActive;
        set => _isOverlayActive = value;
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
            SetPresetMinutesCommand.RaiseCanExecuteChanged();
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

    public string BrowserPolicyStatusText
    {
        get => _browserPolicyStatusText;
        private set { _browserPolicyStatusText = value; OnPropertyChanged(); }
    }

    public int SlipUpCount
    {
        get => _slipUpCount;
        private set { _slipUpCount = value; OnPropertyChanged(); }
    }

    public string LastAllowedProcessName => _watcherEngine.LastAllowedProcessName;

    public bool TryReturnToAllowedApp() => _watcherEngine.TryReturnToLastAllowedApp();

    public void AddAppFromExecutablePath(string executablePath)
    {
        if (IsLocked || string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            return;
        }

        var stem = WindowsSystemAllowlist.NormalizeProcessName(Path.GetFileName(executablePath));
        if (string.IsNullOrWhiteSpace(stem))
        {
            return;
        }

        var display = FormatFriendlyAppName(executablePath, stem);
        if (AllowedApps.Any(a => a.ProcessName.Equals(stem, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        AllowedApps.Add(BuildAppItem(new AllowedAppEntry
        {
            DisplayName = display,
            ProcessName = stem,
            ExecutablePath = executablePath
        }));
        OnPropertyChanged(nameof(AllowedAppsCount));
        PersistCurrentConfig();
    }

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
            ? $"Locked · Custom Timer ({_customMinutes}m)"
            : "Locked · Strict Stopwatch";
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
            StatusMessage = "Session unlocked";
        }
        else
        {
            StatusMessage = denialReason;
        }

        return ended;
    }

    public void EmergencyRestoreSystemStateSync()
    {
        if (_browserPolicyAppliedForCurrentSession)
        {
            _browserPolicyGuard.RestoreSynchronously(BrowserPolicyGuard.DefaultBackupPath);
            _browserPolicyAppliedForCurrentSession = false;
        }

        if (_hostsAppliedForCurrentSession)
        {
            _hostsGuard.RestoreSynchronously(HostsFileGuard.DefaultBackupPath);
            _hostsAppliedForCurrentSession = false;
        }
    }

    private async Task RecoverOrphanedProtectionBackupsAsync()
    {
        try
        {
            var recoveredPolicy = await _browserPolicyGuard
                .RecoverOrphanedBackupIfNeededAsync(BrowserPolicyGuard.DefaultBackupPath)
                .ConfigureAwait(false);
            await _hostsGuard
                .RecoverOrphanedBackupIfNeededAsync(HostsFileGuard.DefaultBackupPath)
                .ConfigureAwait(false);

            if (recoveredPolicy)
            {
                RunOnUiThread(() => StatusMessage = "Recovered browser policies from previous exit");
            }
        }
        catch
        {
            // Non-fatal on startup.
        }
    }

    private async Task StartNetworkProtectionAsync()
    {
        var allowlist = BuildAllowlistConfig();

        // 1. Start local loopback redirector (127.0.0.1:47891) for loopback checks & offline fallback.
        try
        {
            await _redirectServer.StartAsync().ConfigureAwait(false);
        }
        catch
        {
            // Keep policy guard active even if port 47891 is already bound.
        }

        // 2. Apply strict default-deny Browser Policy (Chrome, Edge, Brave: URLBlocklist=["*"]).
        var policyResult = await _browserPolicyGuard
            .ApplyLockdownPolicyAsync(allowlist, BrowserPolicyGuard.DefaultBackupPath)
            .ConfigureAwait(false);

        _browserPolicyAppliedForCurrentSession = policyResult.Applied;

        // 3. Apply elevated hosts-file guard as an additional network layer.
        var hostsSuffix = string.Empty;
        if (_hostsGuard.IsElevated)
        {
            try
            {
                await _hostsGuard.BackupAsync(HostsFileGuard.DefaultBackupPath).ConfigureAwait(false);
                await _hostsGuard.ApplyLockdownPolicyAsync(allowlist).ConfigureAwait(false);
                _hostsAppliedForCurrentSession = true;
                hostsSuffix = " + hosts guard";
            }
            catch
            {
                hostsSuffix = " (hosts skipped)";
            }
        }

        RunOnUiThread(() =>
        {
            IsBrowserPolicyArmed = policyResult.Applied;
            BrowserPolicyStatusText = policyResult.Applied
                ? $"{policyResult.StatusMessage}{hostsSuffix}"
                : policyResult.StatusMessage;
        });
    }

    private async Task StopProtectionAsync()
    {
        await _watcherEngine.StopAsync().ConfigureAwait(false);
        await _redirectServer.StopAsync().ConfigureAwait(false);

        if (_browserPolicyAppliedForCurrentSession)
        {
            try
            {
                await _browserPolicyGuard.RestoreAsync(BrowserPolicyGuard.DefaultBackupPath).ConfigureAwait(false);
                _browserPolicyAppliedForCurrentSession = false;
            }
            catch
            {
                // Exit hook retries restoration.
            }
        }

        if (_hostsAppliedForCurrentSession)
        {
            try
            {
                await _hostsGuard.RestoreAsync(HostsFileGuard.DefaultBackupPath).ConfigureAwait(false);
                _hostsAppliedForCurrentSession = false;
            }
            catch
            {
                // Exit hook retries restoration.
            }
        }

        RunOnUiThread(() =>
        {
            IsBrowserPolicyArmed = false;
            BrowserPolicyStatusText = _hostsGuard.IsElevated
                ? "Strict Browser Policy restored (HKLM · Chrome, Edge, Brave + hosts guard)"
                : "Strict Browser Policy restored (HKCU · Chrome, Edge, Brave)";
        });
    }

    private void AddApp()
    {
        if (IsLocked || string.IsNullOrWhiteSpace(NewAppInput))
        {
            return;
        }

        var entry = ParseAppEntry(NewAppInput);
        if (entry is null)
        {
            return;
        }

        if (!AllowedApps.Any(a => a.ProcessName.Equals(entry.ProcessName, StringComparison.OrdinalIgnoreCase)))
        {
            AllowedApps.Add(BuildAppItem(entry));
            OnPropertyChanged(nameof(AllowedAppsCount));
            PersistCurrentConfig();
        }

        NewAppInput = string.Empty;
    }

    private void RemoveAppItem(AllowedAppItem item)
    {
        if (IsLocked)
        {
            return;
        }

        if (AllowedApps.Remove(item))
        {
            OnPropertyChanged(nameof(AllowedAppsCount));
            PersistCurrentConfig();
        }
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
            OnPropertyChanged(nameof(AllowedDomainsCount));
            PersistCurrentConfig();
        }

        NewDomainInput = string.Empty;
    }

    private void RemoveDomain(string domain)
    {
        if (IsLocked || string.IsNullOrWhiteSpace(domain))
        {
            return;
        }

        if (AllowedDomains.Remove(domain))
        {
            OnPropertyChanged(nameof(AllowedDomainsCount));
            PersistCurrentConfig();
        }
    }

    private AllowlistConfig BuildAllowlistConfig() => new()
    {
        AllowedApps = AllowedApps.Select(a => a.ToEntry()).ToList(),
        AllowedDomains = [.. AllowedDomains]
    };

    private void PersistCurrentConfig()
    {
        _config.Allowlist = BuildAllowlistConfig();
        _config.EnforceFullscreenOnLockedWindow = _enforceFullscreenOnLockedWindow;
        _config.LastMode = _selectedMode;
        _config.LastCustomMinutes = _customMinutes;
        _stateStore.Save(_config);
    }

    private void TriggerDeepFocusRedFlash()
    {
        IsDeepFocusFlashing = true;
        _deepFocusFlashTimer.Stop();
        _deepFocusFlashTimer.Start();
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

    private static AllowedAppItem BuildAppItem(AllowedAppEntry entry)
    {
        var resolvedPath = AppIconExtractor.ResolveExecutablePath(entry);
        var icon = AppIconExtractor.ExtractIcon(resolvedPath);
        return new AllowedAppItem
        {
            DisplayName = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.ProcessName : entry.DisplayName,
            ProcessName = WindowsSystemAllowlist.NormalizeProcessName(entry.ProcessName),
            ExecutablePath = resolvedPath ?? entry.ExecutablePath,
            Icon = icon
        };
    }

    private static string FormatFriendlyAppName(string executablePath, string stem)
    {
        try
        {
            var versionInfo = System.Diagnostics.FileVersionInfo.GetVersionInfo(executablePath);
            if (!string.IsNullOrWhiteSpace(versionInfo.FileDescription))
            {
                return versionInfo.FileDescription.Trim();
            }

            if (!string.IsNullOrWhiteSpace(versionInfo.ProductName))
            {
                return versionInfo.ProductName.Trim();
            }
        }
        catch
        {
            // Fall back to executable stem.
        }

        return stem;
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
            DisplayName = trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? normalized : trimmed,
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
            var wasHosting = _watcherEngine.IsRunning
                || _redirectServer.IsRunning
                || _hostsAppliedForCurrentSession
                || _browserPolicyAppliedForCurrentSession;
            StatusMessage = "Session complete · lockdown released";
            if (wasHosting)
            {
                RecordSessionEnded(TimeSpan.FromMinutes(_customMinutes), snapshot.BestDeepFocus);
                _ = StopProtectionAsync();
            }
        }

        OnPropertyChanged(nameof(CurrentState));
        OnPropertyChanged(nameof(SessionStateBadgeText));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(IsConfigEditable));
        OnPropertyChanged(nameof(IsStrictStopwatchActive));
        AddAppCommand.RaiseCanExecuteChanged();
        RemoveAppCommand.RaiseCanExecuteChanged();
        AddDomainCommand.RaiseCanExecuteChanged();
        RemoveDomainCommand.RaiseCanExecuteChanged();
        SetPresetMinutesCommand.RaiseCanExecuteChanged();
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
        _deepFocusFlashTimer.Stop();
        EmergencyRestoreSystemStateSync();
        _watcherEngine.Dispose();
        _redirectServer.Dispose();
        _ipcServer.Dispose();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
