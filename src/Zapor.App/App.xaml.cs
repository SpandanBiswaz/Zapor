using System.Reflection;
using System.Windows;
using Zapor.Core.Updates;

namespace Zapor.App;

public partial class App : Application
{
    private readonly IAutoUpdateService _updateService = new GitHubAutoUpdateStub();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Fire-and-forget stub check against GitHub Releases for anti-bypass patches.
        var currentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        _ = CheckForUpdatesSilentlyAsync(currentVersion);
    }

    private async Task CheckForUpdatesSilentlyAsync(Version currentVersion)
    {
        try
        {
            var available = await _updateService.CheckForUpdateAsync(currentVersion);
            if (available is not null)
            {
                // TODO: Stage verified update without breaking an active lockdown session.
            }
        }
        catch
        {
            // Never disrupt startup or lockdown if the update check fails offline.
        }
    }
}
