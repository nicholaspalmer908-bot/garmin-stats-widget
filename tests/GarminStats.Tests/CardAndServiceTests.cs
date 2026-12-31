using System.Net;
using System.Text;
using GarminStats;
using Xunit;

namespace GarminStats.Tests;

public class CardAndServiceTests
{
    [Fact]
    public void Mock_snapshot_renders_nicks_latest_strength_session()
    {
        var snapshot = MockGarminData.Snapshot(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var data = WidgetCardBuilder.BuildDataJson(snapshot);

        Assert.Contains("\"activityType\":\"Strength\"", data);
        Assert.Contains("Dec 28 at 6:11 AM", data);
        Assert.Contains("\"activityDuration\":\"36:44\"", data);
        Assert.Contains("\"activityAvgHr\":\"105\"", data);
        Assert.Contains("\"activityMaxHr\":\"148\"", data);
        Assert.Contains("\"activityCalories\":\"342 kcal\"", data);
        Assert.Contains("342 kcal", data);
        Assert.Contains("8,432 / 10,000", data);
        Assert.Contains("\"caloriesToday\":\"2,184 kcal\"", data);
        Assert.Contains("\"activeCaloriesLine\":\"Active 486 kcal\"", data);
        Assert.Contains("Calories today", WidgetCardBuilder.TemplateJson);
        Assert.Contains("52 bpm", data);
        Assert.Contains("Sleep 82", data);
        Assert.Contains("Body Battery 67", data);
        Assert.Contains("Refresh", WidgetCardBuilder.TemplateJson);
        Assert.Contains("$host.widgetSize", WidgetCardBuilder.TemplateJson);
    }

    [Fact]
    public void Missing_key_card_asks_for_the_key()
    {
        var snapshot = new StatsSnapshot
        {
            MissingKey = true,
            ErrorMessage = StatsService.MissingKeyMessage,
        };
        var data = WidgetCardBuilder.BuildDataJson(snapshot);
        Assert.Contains("\"missingKey\":true", data);
        Assert.Contains("GARMIN_PERSONAL_API_KEY", data);
    }

    [Fact]
    public void Api_key_store_prefers_environment_then_settings_file()
    {
        var dir = NewTempDir();
        File.WriteAllText(Path.Combine(dir, "settings.json"), """{ "apiKey": "file-key-123" }""");

        var fromFile = new ApiKeyStore(dir, _ => null, () => null);
        Assert.Equal("file-key-123", fromFile.ReadApiKey());

        var fromEnv = new ApiKeyStore(dir, name => name == ApiKeyStore.EnvironmentVariableName ? "env-key-456" : null, () => null);
        Assert.Equal("env-key-456", fromEnv.ReadApiKey());

        var fromRegistry = new ApiKeyStore(dir, _ => null, () => "registry-key-789");
        Assert.Equal("registry-key-789", fromRegistry.ReadApiKey());
    }

    [Fact]
    public async Task Refresh_uses_cache_when_garmin_fails()
    {
        var dir = NewTempDir();
        var cache = new StatsCache(dir);
        cache.Save(MockGarminData.Snapshot());

        var keys = new ApiKeyStore(dir, name => name == ApiKeyStore.EnvironmentVariableName ? "test-key" : null, () => null);
        var service = new StatsService(
            keys,
            cache,
            () => new GarminApiClient(() => "test-key", new HttpClient(new FailingHandler()), "https://example.test"));

        var snapshot = await service.RefreshAsync();
        Assert.True(snapshot.FromCache);
        Assert.Equal("Strength", snapshot.LatestActivity?.Type);
        Assert.Contains("Showing last saved stats", snapshot.ErrorMessage);
    }

    [Fact]
    public async Task Client_exchanges_api_key_for_bearer_token_and_reads_activities()
    {
        var handler = new ScriptedHandler();
        using var client = new GarminApiClient(() => "personal-key", new HttpClient(handler), "https://example.test");

        var json = await client.GetJsonAsync("/activitylist-service/activities/search/activities", new Dictionary<string, string?>
        {
            ["start"] = "0",
            ["limit"] = "1",
        });

        var activity = GarminParsers.ParseLatestActivity(json);
        Assert.Equal("Strength", activity?.Type);
        Assert.Equal("ApiKey personal-key", handler.TokenAuthorization);
        Assert.Equal("Bearer test-token", handler.DataAuthorization);
        Assert.Contains("limit=1", handler.LastDataUrl);
    }

    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "garmin-stats-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("down"),
            });
    }

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        public string? TokenAuthorization { get; private set; }
        public string? DataAuthorization { get; private set; }
        public string LastDataUrl { get; private set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.Contains("personal-api-key/token", StringComparison.Ordinal))
            {
                TokenAuthorization = request.Headers.GetValues("Authorization").Single();
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("test-token", Encoding.UTF8, "text/plain"),
                });
            }

            DataAuthorization = request.Headers.Authorization?.ToString();
            LastDataUrl = request.RequestUri!.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(MockGarminData.ActivitiesJson, Encoding.UTF8, "application/json"),
            });
        }
    }
}
