using System.Text.Json;

namespace GarminStats;

public sealed class DesktopCardModel
{
    public string Title { get; init; } = "Garmin Stats";
    public bool MissingKey { get; init; }
    public string MissingKeyMessage { get; init; } = "";
    public string ActivityType { get; init; } = "No recent activity";
    public string ActivityWhen { get; init; } = "—";
    public string ActivitySummary { get; init; } = "";
    public string StepsLine { get; init; } = "—";
    public string RestingHr { get; init; } = "—";
    public bool HasRecovery { get; init; }
    public string RecoveryLine { get; init; } = "";
    public bool HasError { get; init; }
    public string ErrorMessage { get; init; } = "";
    public string UpdatedLine { get; init; } = "";

    public static DesktopCardModel FromSnapshot(StatsSnapshot snapshot)
    {
        using var doc = JsonDocument.Parse(WidgetCardBuilder.BuildDataJson(snapshot));
        var root = doc.RootElement;
        return new DesktopCardModel
        {
            Title = ReadString(root, "title", "Garmin Stats"),
            MissingKey = root.GetProperty("missingKey").GetBoolean(),
            MissingKeyMessage = ReadString(root, "missingKeyMessage", StatsService.MissingKeyMessage),
            ActivityType = ReadString(root, "activityType", "No recent activity"),
            ActivityWhen = ReadString(root, "activityWhen", "—"),
            ActivitySummary = ReadString(root, "activitySummary", ""),
            StepsLine = ReadString(root, "stepsLine", "—"),
            RestingHr = ReadString(root, "restingHr", "—"),
            HasRecovery = root.GetProperty("hasRecovery").GetBoolean(),
            RecoveryLine = ReadString(root, "recoveryLine", ""),
            HasError = root.GetProperty("hasError").GetBoolean(),
            ErrorMessage = ReadString(root, "errorMessage", ""),
            UpdatedLine = ReadString(root, "updatedLine", ""),
        };
    }

    private static string ReadString(JsonElement root, string name, string fallback) =>
        root.TryGetProperty(name, out var value) ? value.GetString() ?? fallback : fallback;
}
