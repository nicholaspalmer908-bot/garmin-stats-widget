using System.Text.Json;

namespace GarminStats;

public sealed class DesktopCardSettings
{
    public int? X { get; set; }
    public int? Y { get; set; }
    public bool Locked { get; set; }
    public bool StartWithWindows { get; set; } = true;

    public static string DefaultPath(string? dataDirectory = null) =>
        Path.Combine(dataDirectory ?? ApiKeyStore.DefaultDataDirectory(), "desktop.json");

    public static DesktopCardSettings Load(string? path = null)
    {
        var file = path ?? DefaultPath();
        try
        {
            if (!File.Exists(file))
            {
                return new DesktopCardSettings();
            }

            return JsonSerializer.Deserialize<DesktopCardSettings>(File.ReadAllText(file), Options)
                   ?? new DesktopCardSettings();
        }
        catch
        {
            return new DesktopCardSettings();
        }
    }

    public void Save(string? path = null)
    {
        var file = path ?? DefaultPath();
        var directory = Path.GetDirectoryName(file);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(this, Options);
        var temp = file + ".tmp";
        File.WriteAllText(temp, json);
        File.Copy(temp, file, overwrite: true);
        File.Delete(temp);
    }

    public PointInt ResolvePosition(int screenWidth, int screenHeight, int cardWidth, int cardHeight, int margin = 24)
    {
        var x = X ?? Math.Max(margin, screenWidth - cardWidth - margin);
        var y = Y ?? Math.Max(margin, screenHeight - cardHeight - margin - 48);
        x = Math.Clamp(x, 0, Math.Max(0, screenWidth - cardWidth));
        y = Math.Clamp(y, 0, Math.Max(0, screenHeight - cardHeight));
        return new PointInt(x, y);
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };
}

public readonly record struct PointInt(int X, int Y);
