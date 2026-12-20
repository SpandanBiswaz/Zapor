using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zapor.Core.Interop;

namespace Zapor.Watcher.Services;

/// <summary>
/// Background Windows Service skeleton designed to auto-restart if terminated in Task Manager.
///
/// Service recovery configuration (applied later by installer / elevated setup script):
///   sc create ZaporWatcherService binPath= "<path>\Zapor.Watcher.exe" start= auto
///   sc failure ZaporWatcherService reset= 0 actions= restart/1000/restart/1000/restart/1000
///   sc failureflag ZaporWatcherService 1
///
/// TODO (Phase 1 implementation):
///   1. Implement IProcessMonitor using Win32 GetForegroundWindow / GetWindowThreadProcessId / IsIconic.
///   2. Compare foreground + launched processes against the active AllowlistConfig (default-deny).
///   3. Detect minimize / fullscreen-exit transitions on the locked study view.
///   4. Notify Zapor.App via named pipe (ZaporConstants.IpcPipeName) to raise BLOCKED! and reset Deep Focus.
///   5. Pair with a companion watchdog task or SCM recovery policy for anti-kill resilience.
/// </summary>
public sealed class WatchdogServiceStub : BackgroundService
{
    private readonly ILogger<WatchdogServiceStub> _logger;

    public WatchdogServiceStub(ILogger<WatchdogServiceStub> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "{ServiceName} scaffold started (IPC pipe: {PipeName}). Monitoring loop is stubbed.",
            ZaporConstants.ServiceName,
            ZaporConstants.IpcPipeName);

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                // Placeholder tick: poll IProcessMonitor + check ActiveLockState over IPC.
            }
        }
        catch (OperationCanceledException)
        {
            // Expected during controlled service shutdown.
        }
    }
}
