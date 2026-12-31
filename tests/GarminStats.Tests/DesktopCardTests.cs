using GarminStats;
using Xunit;

namespace GarminStats.Tests;

public class DesktopCardTests
{
    [Fact]
    public void Desktop_card_shows_the_same_live_fields_as_the_widget()
    {
        var snapshot = MockGarminData.Snapshot(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var card = DesktopCardModel.FromSnapshot(snapshot);

        Assert.Equal("Garmin Stats (sample)", card.Title);
        Assert.False(card.MissingKey);
        Assert.Equal("Strength", card.ActivityType);
        Assert.Contains("Dec 28 at 6:11 AM", card.ActivityWhen);
        Assert.Contains("36:44", card.ActivitySummary);
        Assert.Contains("105", card.ActivitySummary);
        Assert.Contains("148", card.ActivitySummary);
        Assert.Contains("342 kcal", card.ActivitySummary);
        Assert.Equal("342 kcal", card.ActivityCalories);
        Assert.Equal("8,432 / 10,000", card.StepsLine);
        Assert.Equal(8432, card.Steps);
        Assert.Equal(10000, card.StepGoal);
        Assert.Equal("2,184 kcal", card.CaloriesToday);
        Assert.Equal("Active 486 kcal", card.ActiveCaloriesLine);
        Assert.Equal(82, card.SleepScore);
        Assert.Equal(67, card.BodyBattery);
        Assert.Equal("52 bpm", card.RestingHr);
        Assert.True(card.HasRecovery);
        Assert.Contains("Sleep 82", card.RecoveryLine);
        Assert.Contains("Body Battery 67", card.RecoveryLine);
    }

    [Fact]
    public void Desktop_card_asks_for_the_same_api_key()
    {
        var card = DesktopCardModel.FromSnapshot(new StatsSnapshot
        {
            MissingKey = true,
            ErrorMessage = StatsService.MissingKeyMessage,
        });

        Assert.True(card.MissingKey);
        Assert.Contains("GARMIN_PERSONAL_API_KEY", card.MissingKeyMessage);
    }

    [Fact]
    public void Desktop_settings_round_trip_position_and_lock()
    {
        var path = Path.Combine(Path.GetTempPath(), "garmin-stats-tests", Guid.NewGuid().ToString("N"), "desktop.json");
        var settings = new DesktopCardSettings
        {
            X = 120,
            Y = 80,
            Locked = true,
            StartWithWindows = false,
        };
        settings.Save(path);

        var loaded = DesktopCardSettings.Load(path);
        Assert.Equal(120, loaded.X);
        Assert.Equal(80, loaded.Y);
        Assert.True(loaded.Locked);
        Assert.False(loaded.StartWithWindows);
    }

    [Fact]
    public void Desktop_settings_default_to_the_bottom_right_and_stay_on_screen()
    {
        var settings = new DesktopCardSettings();
        var point = settings.ResolvePosition(1920, 1080, 340, 292);
        Assert.True(point.X > 1000);
        Assert.True(point.Y > 600);

        settings.X = 5000;
        settings.Y = -20;
        var clamped = settings.ResolvePosition(1920, 1080, 340, 292);
        Assert.Equal(1580, clamped.X);
        Assert.Equal(0, clamped.Y);
    }

    [Fact]
    public void Launch_mode_keeps_com_activation_separate_from_the_desktop_card()
    {
        Assert.True(AppLaunch.IsComServer(["-RegisterProcessAsComServer"]));
        Assert.False(AppLaunch.IsDesktop(["-RegisterProcessAsComServer"]));
        Assert.True(AppLaunch.IsPreview(["--preview"]));
        Assert.True(AppLaunch.IsDesktop([]));
        Assert.True(AppLaunch.IsDesktop(["--desktop"]));
        Assert.True(AppLaunch.IsRenderCard(["--render-card"]));
        Assert.Equal(TimeSpan.FromMinutes(20), RefreshDefaults.Interval);
    }

    [Fact]
    public void App_update_reads_a_newer_appinstaller_version()
    {
        const string xml = """
            <AppInstaller Version="1.0.0.3" Uri="https://example.test/app.appinstaller">
              <MainPackage Name="Nick.GarminStats" Version="1.0.0.3" />
            </AppInstaller>
            """;

        Assert.True(AppUpdate.TryReadAppInstallerVersion(xml, out var latest));
        Assert.Equal(new Version(1, 0, 0, 3), latest);
        Assert.True(AppUpdate.IsNewer(new Version(1, 0, 0, 2), latest));
        Assert.False(AppUpdate.IsNewer(latest, latest));
    }
}
