using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zapor.Core.Interop;
using Zapor.Core.Models;

namespace Zapor.Watcher.Services;

/// <summary>
/// Standalone background Windows Service hosting the real Win32 foreground/minimize/fullscreen
/// watcher and notifying Zapor.App over the ZaporLockPipe named pipe.
/// </summary>
public sealed class WatchdogService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IProcessMonitor _processMonitor;
    private readonly IIpcNotifier _ipcNotifier;
    private readonly ILogger<WatchdogService> _logger;
    private readonly string _configPath;

    private AllowlistConfig _cachedAllowlist = AllowlistConfig.CreateDefault();
    private bool _cachedEnforceFullscreen;
    private DateTimeOffset _lastConfigRead = DateTimeOffset.MinValue;
    private bool _isLockActive;

    public WatchdogService(
        IProcessMonitor processMonitor,
        IIpcNotifier ipcNotifier,
        ILogger<WatchdogService> logger)
    {
        _processMonitor = processMonitor;
        _ipcNotifier = ipcNotifier;
        _logger = logger;
        _configPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Zapor",
            "config.json");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "{ServiceName} started (IPC pipe: {PipeName}).",
            ZaporConstants.ServiceName,
            ZaporConstants.IpcPipeName);

        using var engine = new WindowWatcherEngine(
            _processMonitor,
            _ipcNotifier,
            () => _cachedAllowlist,
            () => _isLockActive,
            () => _cachedEnforceFullscreen);

        using var syncTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        try
        {
            while (await syncTimer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                RefreshConfigIfNeeded();
                var lockState = await _ipcNotifier.RequestCurrentLockStateAsync(stoppingToken).ConfigureAwait(false);
                _isLockActive = lockState?.IsActive == true;
                await engine.EvaluateOnceAsync(stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected during service shutdown.
        }
    }

    private void RefreshConfigIfNeeded()
    {
        var now = DateTimeOffset.UtcNow;
        if ((now - _lastConfigRead) < TimeSpan.FromSeconds(2))
        {
            return;
        }

        _lastConfigRead = now;
        try
        {
            if (!File.Exists(_configPath))
            {
                return;
            }

            var json = File.ReadAllText(_configPath);
            var config = JsonSerializer.Deserialize<ZaporConfig>(json, JsonOptions);
            if (config is not null)
            {
                _cachedAllowlist = config.Allowlist ?? AllowlistConfig.CreateDefault();
                _cachedEnforceFullscreen = config.EnforceFullscreenOnLockedWindow;
            }
        }
        catch
        {
            // Keep last valid allowlist if config.json is mid-write.
        }
    }
}
