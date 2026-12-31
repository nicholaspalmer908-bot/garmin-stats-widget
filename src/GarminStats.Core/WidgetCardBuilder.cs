using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GarminStats;

public static class WidgetCardBuilder
{
    public const string TemplateJson = """
        {
          "type": "AdaptiveCard",
          "$schema": "http://adaptivecards.io/schemas/adaptive-card.json",
          "version": "1.5",
          "body": [
            {
              "type": "TextBlock",
              "text": "${title}",
              "weight": "Bolder",
              "size": "Small",
              "isSubtle": true,
              "wrap": true
            },
            {
              "type": "TextBlock",
              "text": "${missingKeyMessage}",
              "wrap": true,
              "$when": "${missingKey == true}"
            },
            {
              "type": "Container",
              "$when": "${missingKey != true}",
              "items": [
                {
                  "type": "TextBlock",
                  "text": "${activityType}",
                  "weight": "Bolder",
                  "size": "Large",
                  "wrap": true,
                  "spacing": "Small"
                },
                {
                  "type": "TextBlock",
                  "text": "${activityWhen}",
                  "isSubtle": true,
                  "wrap": true,
                  "spacing": "None"
                },
                {
                  "type": "TextBlock",
                  "text": "${activitySummary}",
                  "wrap": true,
                  "spacing": "Small",
                  "$when": "${$host.widgetSize == \"small\"}"
                },
                {
                  "type": "FactSet",
                  "spacing": "Small",
                  "$when": "${$host.widgetSize != \"small\"}",
                  "facts": [
                    { "title": "Duration", "value": "${activityDuration}" },
                    { "title": "Avg HR", "value": "${activityAvgHr}" },
                    { "title": "Max HR", "value": "${activityMaxHr}" },
                    { "title": "Activity", "value": "${activityCalories}" }
                  ]
                },
                {
                  "type": "ColumnSet",
                  "spacing": "Medium",
                  "columns": [
                    {
                      "type": "Column",
                      "width": "stretch",
                      "items": [
                        { "type": "TextBlock", "text": "Steps", "isSubtle": true, "spacing": "None" },
                        { "type": "TextBlock", "text": "${stepsLine}", "weight": "Bolder", "wrap": true, "spacing": "None", "size": "Medium" }
                      ]
                    },
                    {
                      "type": "Column",
                      "width": "stretch",
                      "$when": "${$host.widgetSize != \"small\"}",
                      "items": [
                        { "type": "TextBlock", "text": "Calories today", "isSubtle": true, "spacing": "None", "wrap": true },
                        { "type": "TextBlock", "text": "${caloriesToday}", "weight": "Bolder", "wrap": true, "spacing": "None", "size": "Medium" },
                        { "type": "TextBlock", "text": "${activeCaloriesLine}", "isSubtle": true, "wrap": true, "spacing": "None", "size": "Small", "$when": "${hasActiveCalories == true}" }
                      ]
                    },
                    {
                      "type": "Column",
                      "width": "stretch",
                      "items": [
                        { "type": "TextBlock", "text": "Resting HR", "isSubtle": true, "spacing": "None" },
                        { "type": "TextBlock", "text": "${restingHr}", "weight": "Bolder", "wrap": true, "spacing": "None" }
                      ]
                    }
                  ]
                },
                {
                  "type": "TextBlock",
                  "text": "${caloriesTodayLine}",
                  "wrap": true,
                  "spacing": "Small",
                  "$when": "${$host.widgetSize == \"small\" && hasCaloriesToday == true}"
                },
                {
                  "type": "TextBlock",
                  "text": "${recoveryLine}",
                  "isSubtle": true,
                  "wrap": true,
                  "spacing": "Small",
                  "$when": "${hasRecovery == true && $host.widgetSize != \"small\"}"
                },
                {
                  "type": "TextBlock",
                  "text": "${recoveryLine}",
                  "isSubtle": true,
                  "wrap": true,
                  "spacing": "Small",
                  "$when": "${hasRecovery == true && $host.widgetSize == \"small\"}"
                }
              ]
            },
            {
              "type": "TextBlock",
              "text": "${errorMessage}",
              "color": "Warning",
              "wrap": true,
              "size": "Small",
              "spacing": "Small",
              "$when": "${hasError == true}"
            },
            {
              "type": "TextBlock",
              "text": "${updatedLine}",
              "isSubtle": true,
              "size": "Small",
              "spacing": "Medium",
              "wrap": true,
              "$when": "${missingKey != true}"
            }
          ],
          "actions": [
            {
              "type": "Action.Execute",
              "title": "Refresh",
              "verb": "refresh",
              "$when": "${$host.isUserContextAuthenticated != false}"
            }
          ]
        }
        """;

    public static string BuildDataJson(StatsSnapshot snapshot)
    {
        var activity = snapshot.LatestActivity;
        var today = snapshot.Today;
        var sleep = snapshot.Sleep;
        var recoveryParts = new List<string>();
        if (sleep?.Score is int score)
        {
            recoveryParts.Add($"Sleep {score}");
        }

        if (today?.BodyBattery is int battery)
        {
            recoveryParts.Add($"Body Battery {battery}");
        }

        var data = new JsonObject
        {
            ["title"] = snapshot.Mock ? "Garmin Stats (sample)" : "Garmin Stats",
            ["missingKey"] = snapshot.MissingKey,
            ["missingKeyMessage"] = snapshot.ErrorMessage ?? StatsService.MissingKeyMessage,
            ["activityType"] = activity?.Type ?? "No recent activity",
            ["activityWhen"] = activity is null ? "—" : GarminParsers.FormatWhen(activity.StartLocal),
            ["activityDuration"] = activity is null ? "—" : GarminParsers.FormatDuration(activity.DurationSeconds),
            ["activityAvgHr"] = FormatHr(activity?.AverageHr),
            ["activityMaxHr"] = FormatHr(activity?.MaxHr),
            ["activityCalories"] = activity?.Calories is int cal ? $"{cal.ToString(CultureInfo.InvariantCulture)} kcal" : "—",
            ["activitySummary"] = activity is null
                ? "No recent activity"
                : $"{GarminParsers.FormatDuration(activity.DurationSeconds)}  ·  Avg {FormatHr(activity.AverageHr)}  ·  Max {FormatHr(activity.MaxHr)}  ·  {activity.Calories?.ToString(CultureInfo.InvariantCulture) ?? "—"} kcal",
            ["stepsLine"] = FormatSteps(today),
            ["caloriesToday"] = FormatKcal(today?.TotalCalories),
            ["activeCaloriesLine"] = today?.ActiveCalories is int active
                ? $"Active {active.ToString("N0", CultureInfo.InvariantCulture)} kcal"
                : "",
            ["hasActiveCalories"] = today?.ActiveCalories is not null,
            ["hasCaloriesToday"] = today?.TotalCalories is not null,
            ["caloriesTodayLine"] = FormatCaloriesTodayLine(today),
            ["restingHr"] = today?.RestingHeartRate is int rhr ? $"{rhr} bpm" : "—",
            ["hasRecovery"] = recoveryParts.Count > 0,
            ["recoveryLine"] = recoveryParts.Count == 0 ? "" : string.Join("   ·   ", recoveryParts),
            ["hasError"] = !string.IsNullOrWhiteSpace(snapshot.ErrorMessage) && !snapshot.MissingKey,
            ["errorMessage"] = snapshot.ErrorMessage ?? "",
            ["updatedLine"] = FormatUpdated(snapshot),
        };

        return data.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    public static IReadOnlyDictionary<string, string> PreviewLines(StatsSnapshot snapshot, string size)
    {
        using var doc = JsonDocument.Parse(BuildDataJson(snapshot));
        var root = doc.RootElement;
        var lines = new Dictionary<string, string>
        {
            ["size"] = size,
            ["title"] = root.GetProperty("title").GetString() ?? "",
            ["missingKey"] = root.GetProperty("missingKey").GetBoolean().ToString(),
            ["activityType"] = root.GetProperty("activityType").GetString() ?? "",
            ["activityWhen"] = root.GetProperty("activityWhen").GetString() ?? "",
            ["activityDuration"] = root.GetProperty("activityDuration").GetString() ?? "",
            ["activityAvgHr"] = root.GetProperty("activityAvgHr").GetString() ?? "",
            ["activityMaxHr"] = root.GetProperty("activityMaxHr").GetString() ?? "",
            ["activityCalories"] = root.GetProperty("activityCalories").GetString() ?? "",
            ["stepsLine"] = root.GetProperty("stepsLine").GetString() ?? "",
            ["caloriesToday"] = root.GetProperty("caloriesToday").GetString() ?? "",
            ["activeCaloriesLine"] = root.GetProperty("activeCaloriesLine").GetString() ?? "",
            ["caloriesTodayLine"] = root.GetProperty("caloriesTodayLine").GetString() ?? "",
            ["restingHr"] = root.GetProperty("restingHr").GetString() ?? "",
            ["recoveryLine"] = root.GetProperty("recoveryLine").GetString() ?? "",
            ["updatedLine"] = root.GetProperty("updatedLine").GetString() ?? "",
        };
        return lines;
    }

    private static string FormatHr(int? value) =>
        value is int hr ? hr.ToString(CultureInfo.InvariantCulture) : "—";

    private static string FormatKcal(int? value) =>
        value is int calories
            ? $"{calories.ToString("N0", CultureInfo.InvariantCulture)} kcal"
            : "—";

    private static string FormatCaloriesTodayLine(DailyStats? today)
    {
        if (today?.TotalCalories is not int total)
        {
            return "";
        }

        var line = $"{total.ToString("N0", CultureInfo.InvariantCulture)} kcal today";
        return today.ActiveCalories is int active
            ? $"{line}  ·  Active {active.ToString("N0", CultureInfo.InvariantCulture)} kcal"
            : line;
    }

    private static string FormatSteps(DailyStats? today)
    {
        if (today?.Steps is not int steps)
        {
            return "—";
        }

        var formatted = steps.ToString("N0", CultureInfo.InvariantCulture);
        return today.StepGoal is int goal
            ? $"{formatted} / {goal.ToString("N0", CultureInfo.InvariantCulture)}"
            : formatted;
    }

    private static string FormatUpdated(StatsSnapshot snapshot)
    {
        var stamp = snapshot.FetchedAt.ToLocalTime().ToString("h:mm tt", CultureInfo.InvariantCulture);
        if (snapshot.Mock)
        {
            return $"Sample data · {stamp}";
        }

        if (snapshot.FromCache)
        {
            return $"Last saved · {stamp}";
        }

        return $"Updated {stamp}";
    }
}
