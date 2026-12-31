using GarminStats;
using Xunit;

namespace GarminStats.Tests;

public class ParserTests
{
    [Fact]
    public void ParseLatestActivity_reads_strength_session_fields()
    {
        var json = File.ReadAllText(Fixture("activities.json"));
        var activity = GarminParsers.ParseLatestActivity(json);

        Assert.NotNull(activity);
        Assert.Equal("Strength", activity!.Type);
        Assert.Equal(new DateTime(2026, 12, 28, 6, 11, 0), activity.StartLocal);
        Assert.Equal("36:44", GarminParsers.FormatDuration(activity.DurationSeconds));
        Assert.Equal(105, activity.AverageHr);
        Assert.Equal(148, activity.MaxHr);
        Assert.Equal(342, activity.Calories);
        Assert.Equal("Dec 28 at 6:11 AM", GarminParsers.FormatWhen(activity.StartLocal));
    }

    [Fact]
    public void ParseLatestActivity_accepts_wrapped_activity_list()
    {
        const string json = """
            { "activityList": [ { "activityType": { "typeKey": "running" }, "startTimeLocal": "2026-12-26T07:02:11.0", "duration": 1800, "averageHR": 138.4, "maxHR": 162, "calories": 410.2 } ] }
            """;

        var activity = GarminParsers.ParseLatestActivity(json);
        Assert.NotNull(activity);
        Assert.Equal("Run", activity!.Type);
        Assert.Equal(138, activity.AverageHr);
        Assert.Equal(410, activity.Calories);
    }

    [Fact]
    public void ParseDailySummary_reads_steps_goal_resting_hr_and_body_battery()
    {
        var daily = GarminParsers.ParseDailySummary(File.ReadAllText(Fixture("daily-summary.json")));
        Assert.Equal(8432, daily.Steps);
        Assert.Equal(10000, daily.StepGoal);
        Assert.Equal(52, daily.RestingHeartRate);
        Assert.Equal(67, daily.BodyBattery);
        Assert.Equal(2184, daily.TotalCalories);
        Assert.Equal(486, daily.ActiveCalories);
        Assert.Equal(1698, daily.BmrCalories);
    }

    [Fact]
    public void ParseDailySummary_reads_v2_nested_fields()
    {
        var daily = GarminParsers.ParseDailySummary(File.ReadAllText(Fixture("daily-summary-v2.json")));
        Assert.Equal(9100, daily.Steps);
        Assert.Equal(10000, daily.StepGoal);
        Assert.Equal(51, daily.RestingHeartRate);
        Assert.Equal(70, daily.BodyBattery);
        Assert.Equal(2310, daily.TotalCalories);
        Assert.Equal(512, daily.ActiveCalories);
        Assert.Equal(1798, daily.BmrCalories);
    }

    [Fact]
    public void ParseDailySummary_adds_active_and_bmr_when_total_is_missing()
    {
        const string json = """
            { "activeKilocalories": 420.4, "bmrKilocalories": 1600.2, "netCalorieGoal": 1800 }
            """;

        var daily = GarminParsers.ParseDailySummary(json);
        Assert.Equal(2020, daily.TotalCalories);
        Assert.Equal(420, daily.ActiveCalories);
        Assert.Equal(1600, daily.BmrCalories);
    }

    [Fact]
    public void ParseSleep_reads_overall_score()
    {
        var sleep = GarminParsers.ParseSleep(File.ReadAllText(Fixture("sleep.json")));
        Assert.Equal(82, sleep.Score);
        Assert.Equal("2026-12-30", sleep.CalendarDate);
    }

    [Fact]
    public void ParseAccessToken_accepts_plain_text_and_json()
    {
        Assert.Equal("abc.def", GarminParsers.ParseAccessToken("\"abc.def\""));
        Assert.Equal("tok_123", GarminParsers.ParseAccessToken("""{"access_token":"tok_123","expires_in":86400}"""));
        Assert.Equal(86400, GarminParsers.ParseExpiresInSeconds("""{"access_token":"tok_123","expires_in":86400}"""));
    }

    [Fact]
    public void ParseRestingHeartRate_reads_daily_heart_rate_payload()
    {
        const string json = """{ "restingHeartRate": 52, "minHeartRate": 48 }""";
        Assert.Equal(52, GarminParsers.ParseRestingHeartRate(json));
    }

    private static string Fixture(string name) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
}
