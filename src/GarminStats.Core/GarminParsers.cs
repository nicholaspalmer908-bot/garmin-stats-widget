using System.Globalization;
using System.Text.Json;

namespace GarminStats;

public static class GarminParsers
{
    public static LatestActivity? ParseLatestActivity(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement? newest = null;
        DateTime? newestStart = null;

        foreach (var item in JsonHelp.ArrayOrSelf(doc.RootElement))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var start = JsonHelp.ParseLocalDateTime(JsonHelp.Text(item, "startTimeLocal", "startTimeGMT"));
            if (newest is null || (start is not null && (newestStart is null || start > newestStart)))
            {
                newest = item;
                newestStart = start;
            }
        }

        if (newest is null && doc.RootElement.ValueKind == JsonValueKind.Object &&
            JsonHelp.Prop(doc.RootElement, "activityId", "activityName", "averageHR") is not null)
        {
            newest = doc.RootElement;
        }

        return newest is null ? null : ParseActivity(newest.Value);
    }

    public static LatestActivity ParseActivity(JsonElement activity)
    {
        var typeKey = JsonHelp.Text(activity, "activityTypeDTO", "activityType");
        var typeObject = JsonHelp.Object(activity, "activityType", "activityTypeDTO");
        if (typeObject is not null)
        {
            typeKey = JsonHelp.Text(typeObject.Value, "typeKey", "typeId") ?? typeKey;
        }

        var duration = JsonHelp.Number(activity, "duration")
                       ?? JsonHelp.Number(activity, "elapsedDuration")
                       ?? JsonHelp.Number(activity, "movingDuration")
                       ?? 0;

        return new LatestActivity
        {
            Type = FriendlyActivityType(typeKey),
            Name = JsonHelp.Text(activity, "activityName"),
            StartLocal = JsonHelp.ParseLocalDateTime(JsonHelp.Text(activity, "startTimeLocal", "startTimeGMT")),
            DurationSeconds = duration,
            AverageHr = JsonHelp.Int(activity, "averageHR", "avgHR", "averageHeartRate"),
            MaxHr = JsonHelp.Int(activity, "maxHR", "maxHeartRate"),
            Calories = JsonHelp.Int(activity, "calories", "activeKilocalories"),
        };
    }

    public static DailyStats ParseDailySummary(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = UnwrapDaily(doc.RootElement);
        var heart = JsonHelp.Object(root, "heartRate");
        var battery = JsonHelp.Object(root, "bodyBattery");
        var stepsObject = JsonHelp.Object(root, "steps", "movement");
        var calories = JsonHelp.Object(root, "calories");

        var active = JsonHelp.Int(root, "activeKilocalories", "activeCalories")
                     ?? (calories is null ? null : JsonHelp.Int(calories.Value, "burnedActive", "activeKilocalories"));
        var bmr = JsonHelp.Int(root, "bmrKilocalories", "bmrCalories")
                  ?? (calories is null ? null : JsonHelp.Int(calories.Value, "burnedResting", "bmrKilocalories"));
        var total = JsonHelp.Int(root, "totalKilocalories", "totalCalories")
                    ?? (calories is null ? null : JsonHelp.Int(calories.Value, "burnedTotal", "totalKilocalories"));
        if (total is null && active is int activeValue && bmr is int bmrValue)
        {
            total = activeValue + bmrValue;
        }

        return new DailyStats
        {
            CalendarDate = JsonHelp.Text(root, "calendarDate"),
            Steps = JsonHelp.Int(root, "totalSteps", "steps")
                    ?? (stepsObject is null ? null : JsonHelp.Int(stepsObject.Value, "totalSteps", "steps", "value")),
            StepGoal = JsonHelp.Int(root, "dailyStepGoal", "stepGoal")
                       ?? (stepsObject is null ? null : JsonHelp.Int(stepsObject.Value, "dailyStepGoal", "goal")),
            RestingHeartRate = JsonHelp.Int(root, "restingHeartRate")
                               ?? (heart is null ? null : JsonHelp.Int(heart.Value, "restingValue", "restingHeartRate")),
            BodyBattery = JsonHelp.Int(root, "bodyBatteryMostRecentValue", "bodyBattery")
                          ?? (battery is null
                              ? null
                              : JsonHelp.Int(battery.Value, "latestValue", "mostRecentValue", "endOfDayValue")),
            TotalCalories = total,
            ActiveCalories = active,
            BmrCalories = bmr,
        };
    }

    public static int? ParseRestingHeartRate(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        return JsonHelp.Int(root, "restingHeartRate")
               ?? (JsonHelp.Object(root, "heartRate") is { } heart
                   ? JsonHelp.Int(heart, "restingValue", "restingHeartRate")
                   : null);
    }

    public static SleepStats ParseSleep(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var dto = JsonHelp.Object(root, "dailySleepDTO") ?? root;
        var scores = JsonHelp.Object(dto, "sleepScores");
        var overall = scores is null ? null : JsonHelp.Object(scores.Value, "overall");

        return new SleepStats
        {
            CalendarDate = JsonHelp.Text(dto, "calendarDate") ?? JsonHelp.Text(root, "calendarDate"),
            Score = JsonHelp.Int(dto, "sleepScore")
                    ?? (overall is null ? null : JsonHelp.Int(overall.Value, "value"))
                    ?? (scores is null ? null : JsonHelp.Int(scores.Value, "overallScore", "value")),
        };
    }

    public static string ParseAccessToken(string body)
    {
        var trimmed = body.Trim();
        if (trimmed.Length == 0)
        {
            throw new GarminApiException("Garmin returned an empty access token.");
        }

        if (!trimmed.StartsWith('{'))
        {
            return trimmed.Trim('"');
        }

        using var doc = JsonDocument.Parse(trimmed);
        var token = JsonHelp.Text(doc.RootElement, "access_token", "accessToken", "token");
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new GarminApiException("Garmin token response did not include an access token.");
        }

        return token;
    }

    public static int? ParseExpiresInSeconds(string body)
    {
        var trimmed = body.Trim();
        if (!trimmed.StartsWith('{'))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(trimmed);
        return JsonHelp.Int(doc.RootElement, "expires_in", "expiresIn");
    }

    public static string FriendlyActivityType(string? typeKey)
    {
        if (string.IsNullOrWhiteSpace(typeKey))
        {
            return "Activity";
        }

        return typeKey.Trim().ToLowerInvariant() switch
        {
            "strength_training" => "Strength",
            "indoor_cardio" => "Indoor cardio",
            "treadmill_running" => "Treadmill run",
            "trail_running" => "Trail run",
            "running" => "Run",
            "cycling" or "road_biking" => "Ride",
            "indoor_cycling" => "Indoor ride",
            "walking" => "Walk",
            "hiking" => "Hike",
            "lap_swimming" or "open_water_swimming" or "swimming" => "Swim",
            "yoga" => "Yoga",
            "pilates" => "Pilates",
            "hiit" => "HIIT",
            _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(typeKey.Replace('_', ' ')),
        };
    }

    public static string FormatDuration(double seconds)
    {
        if (seconds < 0)
        {
            seconds = 0;
        }

        var total = (int)Math.Round(seconds);
        var hours = total / 3600;
        var minutes = (total % 3600) / 60;
        var secs = total % 60;
        return hours > 0
            ? $"{hours}:{minutes:00}:{secs:00}"
            : $"{minutes}:{secs:00}";
    }

    public static string FormatWhen(DateTime? startLocal)
    {
        if (startLocal is null)
        {
            return "Unknown time";
        }

        return startLocal.Value.ToString("MMM d 'at' h:mm tt", CultureInfo.InvariantCulture);
    }

    private static JsonElement UnwrapDaily(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                return item;
            }
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var name in new[] { "data", "dailySummaries", "userDailySummary" })
            {
                if (!root.TryGetProperty(name, out var nested))
                {
                    continue;
                }

                if (nested.ValueKind == JsonValueKind.Object)
                {
                    return nested;
                }

                if (nested.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in nested.EnumerateArray())
                    {
                        return item;
                    }
                }
            }
        }

        return root;
    }
}

public sealed class GarminApiException : Exception
{
    public int? StatusCode { get; }

    public GarminApiException(string message, int? statusCode = null, Exception? inner = null)
        : base(message, inner)
    {
        StatusCode = statusCode;
    }
}
