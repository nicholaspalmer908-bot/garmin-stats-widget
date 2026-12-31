using System.Text.RegularExpressions;

namespace GarminStats;

public static class AppUpdate
{
    public const string AppInstallerUrl =
        "https://github.com/nicholaspalmer908-bot/garmin-stats-widget/releases/download/latest/GarminStatsWidget.appinstaller";

    public static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    public static bool TryReadAppInstallerVersion(string xml, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(xml))
        {
            return false;
        }

        var match = Regex.Match(
            xml,
            @"<AppInstaller\b[^>]*\bVersion\s*=\s*""(?<v>\d+\.\d+\.\d+\.\d+)""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            match = Regex.Match(
                xml,
                @"<MainPackage\b[^>]*\bVersion\s*=\s*""(?<v>\d+\.\d+\.\d+\.\d+)""",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        return match.Success && Version.TryParse(match.Groups["v"].Value, out version!);
    }

    public static bool IsNewer(Version current, Version latest) => latest > current;

    public static Version FromPackageVersion(ushort major, ushort minor, ushort build, ushort revision) =>
        new(major, minor, build, revision);
}
