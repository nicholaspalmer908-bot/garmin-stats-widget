namespace GarminStats;

public static class MockGarminData
{
    public const string ActivitiesJson = """
        [
          {
            "activityId": 1001,
            "activityName": "Evening strength",
            "activityType": { "typeKey": "strength_training" },
            "startTimeLocal": "2026-12-28 06:11:00",
            "duration": 2204.0,
            "averageHR": 105,
            "maxHR": 148,
            "calories": 342
          },
          {
            "activityId": 1000,
            "activityName": "Easy run",
            "activityType": { "typeKey": "running" },
            "startTimeLocal": "2026-12-26 07:02:11",
            "duration": 1800,
            "averageHR": 138,
            "maxHR": 162,
            "calories": 410
          }
        ]
        """;

    public const string DailySummaryJson = """
        {
          "calendarDate": "2026-12-30",
          "totalSteps": 8432,
          "dailyStepGoal": 10000,
          "restingHeartRate": 52,
          "bodyBatteryMostRecentValue": 67,
          "totalKilocalories": 2184.0,
          "activeKilocalories": 486.0,
          "bmrKilocalories": 1698.0
        }
        """;

    public const string SleepJson = """
        {
          "dailySleepDTO": {
            "calendarDate": "2026-12-30",
            "sleepTimeSeconds": 27000,
            "sleepScores": {
              "overall": { "value": 82, "qualifierKey": "GOOD" }
            }
          }
        }
        """;

    public const string DailyHeartRateJson = """
        {
          "calendarDate": "2026-12-30",
          "restingHeartRate": 52,
          "minHeartRate": 48,
          "maxHeartRate": 141
        }
        """;

    public static StatsSnapshot Snapshot(DateTimeOffset? fetchedAt = null) =>
        new()
        {
            LatestActivity = GarminParsers.ParseLatestActivity(ActivitiesJson),
            Today = GarminParsers.ParseDailySummary(DailySummaryJson),
            Sleep = GarminParsers.ParseSleep(SleepJson),
            FetchedAt = fetchedAt ?? DateTimeOffset.Now,
            Mock = true,
        };
}
