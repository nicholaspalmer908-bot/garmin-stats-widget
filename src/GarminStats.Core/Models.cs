namespace GarminStats;

public sealed class LatestActivity
{
    public string Type { get; init; } = "Activity";
    public string? Name { get; init; }
    public DateTime? StartLocal { get; init; }
    public double DurationSeconds { get; init; }
    public int? AverageHr { get; init; }
    public int? MaxHr { get; init; }
    public int? Calories { get; init; }
}

public sealed class DailyStats
{
    public string? CalendarDate { get; init; }
    public int? Steps { get; init; }
    public int? StepGoal { get; init; }
    public int? RestingHeartRate { get; init; }
    public int? BodyBattery { get; init; }
    public int? TotalCalories { get; init; }
    public int? ActiveCalories { get; init; }
    public int? BmrCalories { get; init; }

    public DailyStats WithRestingHeartRate(int? restingHeartRate) =>
        new()
        {
            CalendarDate = CalendarDate,
            Steps = Steps,
            StepGoal = StepGoal,
            RestingHeartRate = restingHeartRate ?? RestingHeartRate,
            BodyBattery = BodyBattery,
            TotalCalories = TotalCalories,
            ActiveCalories = ActiveCalories,
            BmrCalories = BmrCalories,
        };

    public DailyStats MergeMissingFrom(DailyStats other) =>
        new()
        {
            CalendarDate = CalendarDate ?? other.CalendarDate,
            Steps = Steps ?? other.Steps,
            StepGoal = StepGoal ?? other.StepGoal,
            RestingHeartRate = RestingHeartRate ?? other.RestingHeartRate,
            BodyBattery = BodyBattery ?? other.BodyBattery,
            TotalCalories = TotalCalories ?? other.TotalCalories,
            ActiveCalories = ActiveCalories ?? other.ActiveCalories,
            BmrCalories = BmrCalories ?? other.BmrCalories,
        };
}

public sealed class SleepStats
{
    public string? CalendarDate { get; init; }
    public int? Score { get; init; }
}

public sealed class StatsSnapshot
{
    public LatestActivity? LatestActivity { get; init; }
    public DailyStats? Today { get; init; }
    public SleepStats? Sleep { get; init; }
    public DateTimeOffset FetchedAt { get; init; } = DateTimeOffset.Now;
    public bool FromCache { get; init; }
    public bool MissingKey { get; init; }
    public bool Mock { get; init; }
    public string? ErrorMessage { get; init; }

    public StatsSnapshot WithStatus(
        bool fromCache = false,
        bool missingKey = false,
        bool mock = false,
        string? errorMessage = null,
        DateTimeOffset? fetchedAt = null) =>
        new()
        {
            LatestActivity = LatestActivity,
            Today = Today,
            Sleep = Sleep,
            FetchedAt = fetchedAt ?? FetchedAt,
            FromCache = fromCache,
            MissingKey = missingKey,
            Mock = mock,
            ErrorMessage = errorMessage,
        };
}

public sealed class CachedStats
{
    public StatsSnapshot Snapshot { get; init; } = new();
    public DateTimeOffset SavedAt { get; init; }
}
