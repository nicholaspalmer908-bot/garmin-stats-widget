using System.Globalization;
using System.Text.Json;

namespace GarminStats;

public sealed class DesktopCardModel
{
    public string Title { get; init; } = "Garmin Stats";
    public bool MissingKey { get; init; }
    public string MissingKeyMessage { get; init; } = "";
    public string ActivityType { get; init; } = "No recent activity";
    public string ActivityWhen { get; init; } = "—";
    public string ActivityDuration { get; init; } = "—";
    public string ActivityAvgHr { get; init; } = "—";
    public string ActivityMaxHr { get; init; } = "—";
    public string ActivityCalories { get; init; } = "—";
    public string ActivitySummary { get; init; } = "";
    public string StepsLine { get; init; } = "—";
    public int? Steps { get; init; }
    public int? StepGoal { get; init; }
    public double StepsProgress { get; init; }
    public string CaloriesToday { get; init; } = "—";
    public string ActiveCaloriesLine { get; init; } = "";
    public string RestingHr { get; init; } = "—";
    public bool HasRecovery { get; init; }
    public string RecoveryLine { get; init; } = "";
    public int? SleepScore { get; init; }
    public int? BodyBattery { get; init; }
    public bool HasError { get; init; }
    public string ErrorMessage { get; init; } = "";
    public string UpdatedLine { get; init; } = "";

    public static DesktopCardModel FromSnapshot(StatsSnapshot snapshot)
    {
        using var doc = JsonDocument.Parse(WidgetCardBuilder.BuildDataJson(snapshot));
        var root = doc.RootElement;
        var steps = snapshot.Today?.Steps;
        var goal = snapshot.Today?.StepGoal;
        var progress = 0d;
        if (steps is int stepCount && goal is int stepGoal && stepGoal > 0)
        {
            progress = Math.Clamp(stepCount / (double)stepGoal, 0, 1);
        }
        else if (steps is int onlySteps && onlySteps > 0)
        {
            progress = 1;
        }

        return new DesktopCardModel
        {
            Title = ReadString(root, "title", "Garmin Stats"),
            MissingKey = root.GetProperty("missingKey").GetBoolean(),
            MissingKeyMessage = ReadString(root, "missingKeyMessage", StatsService.MissingKeyMessage),
            ActivityType = ReadString(root, "activityType", "No recent activity"),
            ActivityWhen = ReadString(root, "activityWhen", "—"),
            ActivityDuration = ReadString(root, "activityDuration", "—"),
            ActivityAvgHr = ReadString(root, "activityAvgHr", "—"),
            ActivityMaxHr = ReadString(root, "activityMaxHr", "—"),
            ActivityCalories = ReadString(root, "activityCalories", "—"),
            ActivitySummary = ReadString(root, "activitySummary", ""),
            StepsLine = ReadString(root, "stepsLine", "—"),
            Steps = steps,
            StepGoal = goal,
            StepsProgress = progress,
            CaloriesToday = ReadString(root, "caloriesToday", "—"),
            ActiveCaloriesLine = ReadString(root, "activeCaloriesLine", ""),
            RestingHr = ReadString(root, "restingHr", "—"),
            HasRecovery = root.GetProperty("hasRecovery").GetBoolean(),
            RecoveryLine = ReadString(root, "recoveryLine", ""),
            SleepScore = snapshot.Sleep?.Score,
            BodyBattery = snapshot.Today?.BodyBattery,
            HasError = root.GetProperty("hasError").GetBoolean(),
            ErrorMessage = ReadString(root, "errorMessage", ""),
            UpdatedLine = ReadString(root, "updatedLine", ""),
        };
    }

    public static string FormatScore(int? value) =>
        value is int number ? number.ToString(CultureInfo.InvariantCulture) : "—";

    private static string ReadString(JsonElement root, string name, string fallback) =>
        root.TryGetProperty(name, out var value) ? value.GetString() ?? fallback : fallback;
}
