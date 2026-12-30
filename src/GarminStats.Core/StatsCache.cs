using System.Text.Json;

namespace GarminStats;

public sealed class StatsCache
{
    private readonly string _path;

    public StatsCache(string? dataDirectory = null)
    {
        var directory = dataDirectory ?? ApiKeyStore.DefaultDataDirectory();
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, "cache.json");
    }

    public string PathOnDisk => _path;

    public StatsSnapshot? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var cached = JsonSerializer.Deserialize<CachedStats>(File.ReadAllText(_path), Options);
            return cached?.Snapshot;
        }
        catch
        {
            return null;
        }
    }

    public void Save(StatsSnapshot snapshot)
    {
        var cached = new CachedStats
        {
            Snapshot = snapshot.WithStatus(fromCache: false, missingKey: false, mock: snapshot.Mock),
            SavedAt = DateTimeOffset.Now,
        };
        var json = JsonSerializer.Serialize(cached, Options);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, json);
        File.Copy(temp, _path, overwrite: true);
        File.Delete(temp);
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };
}
