using System.Reflection;
using System.Windows;
using Zapor.App.Views;
using Zapor.Core.Updates;
using Zapor.Network.Services;

namespace Zapor.App;

public partial class App : Application
{
    private readonly IAutoUpdateService _updateService = new GitHubAutoUpdateStub();
    private readonly HostsFileGuard _exitHostsGuard = new();
    private readonly BrowserPolicyGuard _exitPolicyGuard = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Guaranteed browser policy & hosts-file cleanup on exit or unhandled crash.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => RestoreSystemState();
        DispatcherUnhandledException += (_, _) => RestoreSystemState();

        // Fire-and-forget update check against GitHub Releases.
        var currentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 1, 0);
        _ = CheckForUpdatesSilentlyAsync(currentVersion);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (MainWindow is MainWindow mainWindow)
        {
            mainWindow.EmergencyCleanup();
        }

        RestoreSystemState();
        base.OnExit(e);
    }

    private void RestoreSystemState()
    {
        _exitPolicyGuard.RestoreSynchronously(BrowserPolicyGuard.DefaultBackupPath);
        _exitHostsGuard.RestoreSynchronously(HostsFileGuard.DefaultBackupPath);
    }

    private async Task CheckForUpdatesSilentlyAsync(Version currentVersion)
    {
        try
        {
            var available = await _updateService.CheckForUpdateAsync(currentVersion);
            if (available is not null)
            {
                // Stage verified update without interrupting an active lockdown session.
            }
        }
        catch
        {
            // Never disrupt startup or lockdown if the update check fails offline.
        }
    }
}
