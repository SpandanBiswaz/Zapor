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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Guaranteed hosts-file cleanup on exit or unhandled crash.
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            _exitHostsGuard.RestoreSynchronously(HostsFileGuard.DefaultBackupPath);

        DispatcherUnhandledException += (_, _) =>
            _exitHostsGuard.RestoreSynchronously(HostsFileGuard.DefaultBackupPath);

        // Fire-and-forget update check against GitHub Releases.
        var currentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        _ = CheckForUpdatesSilentlyAsync(currentVersion);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (MainWindow is MainWindow mainWindow)
        {
            mainWindow.EmergencyCleanup();
        }

        _exitHostsGuard.RestoreSynchronously(HostsFileGuard.DefaultBackupPath);
        base.OnExit(e);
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
