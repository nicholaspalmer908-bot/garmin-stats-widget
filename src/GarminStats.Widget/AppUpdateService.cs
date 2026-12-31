using GarminStats;
using GarminStats.Widget.Desktop;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace GarminStats.Widget;

internal static class AppUpdateService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private static int _running;

    public static void StartBackgroundChecks()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            while (true)
            {
                await CheckAndApplyAsync().ConfigureAwait(false);
                await Task.Delay(AppUpdate.CheckInterval).ConfigureAwait(false);
            }
        });
    }

    public static async Task CheckAndApplyAsync()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            return;
        }

        try
        {
            if (!TryGetCurrentVersion(out var current))
            {
                return;
            }

            var xml = await Http.GetStringAsync(AppUpdate.AppInstallerUrl).ConfigureAwait(false);
            if (!AppUpdate.TryReadAppInstallerVersion(xml, out var latest) || !AppUpdate.IsNewer(current, latest))
            {
                return;
            }

            NativeMethods.RegisterApplicationRestart(null, 0);
            var manager = new PackageManager();
            var result = await manager.AddPackageByAppInstallerFileAsync(
                new Uri(AppUpdate.AppInstallerUrl),
                AddPackageByAppInstallerOptions.ForceTargetAppShutdown,
                null).AsTask().ConfigureAwait(false);

            if (result.ExtendedErrorCode is not null)
            {
                // App Installer will retry on the next check if the package is still busy.
            }
        }
        catch
        {
            // Stay on the current version if the update feed is unreachable.
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    private static bool TryGetCurrentVersion(out Version version)
    {
        version = new Version(0, 0, 0, 0);
        try
        {
            var packageVersion = Package.Current.Id.Version;
            version = AppUpdate.FromPackageVersion(
                packageVersion.Major,
                packageVersion.Minor,
                packageVersion.Build,
                packageVersion.Revision);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
