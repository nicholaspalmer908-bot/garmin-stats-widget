namespace GarminStats;

public sealed class StatsService
{
    private readonly ApiKeyStore _keys;
    private readonly StatsCache _cache;
    private readonly Func<GarminApiClient> _clientFactory;
    private readonly Func<DateTime> _today;

    public StatsService(
        ApiKeyStore? keys = null,
        StatsCache? cache = null,
        Func<GarminApiClient>? clientFactory = null,
        Func<DateTime>? today = null)
    {
        _keys = keys ?? new ApiKeyStore();
        _cache = cache ?? new StatsCache(_keys.DataDirectory);
        _clientFactory = clientFactory ?? (() => new GarminApiClient(_keys.ReadApiKey));
        _today = today ?? (() => DateTime.Now);
    }

    public StatsSnapshot LoadCachedOrPlaceholder()
    {
        if (_keys.MockEnabled)
        {
            return MockGarminData.Snapshot();
        }

        if (_keys.ReadApiKey() is null)
        {
            var cached = _cache.Load();
            return cached?.WithStatus(fromCache: true, missingKey: true, errorMessage: MissingKeyMessage)
                   ?? new StatsSnapshot { MissingKey = true, ErrorMessage = MissingKeyMessage };
        }

        return _cache.Load()?.WithStatus(fromCache: true)
               ?? new StatsSnapshot { ErrorMessage = "Loading Garmin stats…" };
    }

    public async Task<StatsSnapshot> RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (_keys.MockEnabled)
        {
            var mock = MockGarminData.Snapshot();
            _cache.Save(mock);
            return mock;
        }

        if (_keys.ReadApiKey() is null)
        {
            var cached = _cache.Load();
            return cached?.WithStatus(fromCache: true, missingKey: true, errorMessage: MissingKeyMessage)
                   ?? new StatsSnapshot { MissingKey = true, ErrorMessage = MissingKeyMessage };
        }

        try
        {
            using var client = _clientFactory();
            var snapshot = await FetchAsync(client, cancellationToken).ConfigureAwait(false);
            _cache.Save(snapshot);
            return snapshot;
        }
        catch (Exception ex)
        {
            var cached = _cache.Load();
            var message = FriendlyError(ex);
            if (cached is not null)
            {
                return cached.WithStatus(fromCache: true, errorMessage: message + " Showing last saved stats.");
            }

            return new StatsSnapshot { ErrorMessage = message };
        }
    }

    public const string MissingKeyMessage =
        "Add your Garmin Personal API key. Set the GARMIN_PERSONAL_API_KEY user environment variable, or put the key in %LOCALAPPDATA%\\GarminStatsWidget\\settings.json.";

    private async Task<StatsSnapshot> FetchAsync(GarminApiClient client, CancellationToken cancellationToken)
    {
        var today = _today();
        var todayText = today.ToString("yyyy-MM-dd");
        var yesterdayText = today.AddDays(-1).ToString("yyyy-MM-dd");

        var activitiesJson = await client.GetJsonAsync(
            "/activitylist-service/activities/search/activities",
            new Dictionary<string, string?>
            {
                ["start"] = "0",
                ["limit"] = "5",
            },
            cancellationToken).ConfigureAwait(false);

        DailyStats? daily = null;
        try
        {
            var dailyJson = await client.GetJsonAsync(
                "/usersummary-service/usersummary/daily",
                new Dictionary<string, string?> { ["calendarDate"] = todayText },
                cancellationToken).ConfigureAwait(false);
            daily = GarminParsers.ParseDailySummary(dailyJson);
        }
        catch (GarminApiException)
        {
            var rangeJson = await client.GetJsonAsync(
                "/usersummary-service/v2/dailysummaries",
                new Dictionary<string, string?>
                {
                    ["startDate"] = todayText,
                    ["endDate"] = todayText,
                },
                cancellationToken).ConfigureAwait(false);
            daily = GarminParsers.ParseDailySummary(rangeJson);
        }

        if (daily.TotalCalories is null)
        {
            try
            {
                var rangeJson = await client.GetJsonAsync(
                    "/usersummary-service/v2/dailysummaries",
                    new Dictionary<string, string?>
                    {
                        ["startDate"] = todayText,
                        ["endDate"] = todayText,
                    },
                    cancellationToken).ConfigureAwait(false);
                daily = daily.MergeMissingFrom(GarminParsers.ParseDailySummary(rangeJson));
            }
            catch (GarminApiException)
            {
                // Calories stay optional if the v2 daily summary is unavailable.
            }
        }

        if (daily.RestingHeartRate is null)
        {
            try
            {
                var hrJson = await client.GetJsonAsync(
                    "/wellness-service/wellness/dailyHeartRate",
                    new Dictionary<string, string?> { ["date"] = todayText },
                    cancellationToken).ConfigureAwait(false);
                daily = daily.WithRestingHeartRate(GarminParsers.ParseRestingHeartRate(hrJson));
            }
            catch (GarminApiException)
            {
                // Resting HR is optional if the daily summary already failed to provide it.
            }
        }

        SleepStats? sleep = await TrySleepAsync(client, todayText, cancellationToken).ConfigureAwait(false)
                            ?? await TrySleepAsync(client, yesterdayText, cancellationToken).ConfigureAwait(false);

        return new StatsSnapshot
        {
            LatestActivity = GarminParsers.ParseLatestActivity(activitiesJson),
            Today = daily,
            Sleep = sleep,
            FetchedAt = DateTimeOffset.Now,
        };
    }

    private static async Task<SleepStats?> TrySleepAsync(GarminApiClient client, string date, CancellationToken cancellationToken)
    {
        try
        {
            var json = await client.GetJsonAsync(
                "/sleep-service/sleep/dailySleep",
                new Dictionary<string, string?> { ["date"] = date },
                cancellationToken).ConfigureAwait(false);
            var sleep = GarminParsers.ParseSleep(json);
            return sleep.Score is null ? null : sleep;
        }
        catch (GarminApiException)
        {
            return null;
        }
    }

    private static string FriendlyError(Exception ex) =>
        ex is GarminApiException garmin ? garmin.Message : "Could not refresh Garmin stats.";
}
