using System.Text.Json;
using Microsoft.Win32;

namespace GarminStats;

public sealed class ApiKeyStore
{
    public const string EnvironmentVariableName = "GARMIN_PERSONAL_API_KEY";
    public const string MockEnvironmentVariableName = "GARMIN_STATS_MOCK";
    public const string SettingsFileName = "settings.json";

    private readonly string _dataDirectory;
    private readonly Func<string, string?> _readEnvironment;
    private readonly Func<string?> _readUserRegistry;

    public ApiKeyStore(
        string? dataDirectory = null,
        Func<string, string?>? readEnvironment = null,
        Func<string?>? readUserRegistry = null)
    {
        _dataDirectory = dataDirectory ?? DefaultDataDirectory();
        _readEnvironment = readEnvironment ?? Environment.GetEnvironmentVariable;
        _readUserRegistry = readUserRegistry ?? ReadUserRegistryKey;
    }

    public string DataDirectory => _dataDirectory;

    public string SettingsPath => Path.Combine(_dataDirectory, SettingsFileName);

    public bool MockEnabled
    {
        get
        {
            var value = _readEnvironment(MockEnvironmentVariableName);
            return IsTruthy(value) || ReadSettings()?.UseMockData == true;
        }
    }

    public string? ReadApiKey()
    {
        var fromProcess = Normalize(_readEnvironment(EnvironmentVariableName));
        if (fromProcess is not null)
        {
            return fromProcess;
        }

        var fromUser = Normalize(_readUserRegistry());
        if (fromUser is not null)
        {
            return fromUser;
        }

        return Normalize(ReadSettings()?.ApiKey);
    }

    public static string DefaultDataDirectory()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(local, "GarminStatsWidget");
    }

    private SettingsFile? ReadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return null;
            }

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize<SettingsFile>(json, SerializerOptions);
        }
        catch
        {
            return null;
        }
    }

    private static string? ReadUserRegistryKey()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey("Environment");
            return key?.GetValue(EnvironmentVariableName) as string;
        }
        catch
        {
            return null;
        }
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.All(ch => ch is >= (char)0x21 and <= (char)0x7e) ? trimmed : null;
    }

    private static bool IsTruthy(string? value) =>
        value is not null &&
        (value.Equals("1", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("yes", StringComparison.OrdinalIgnoreCase));

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private sealed class SettingsFile
    {
        public string? ApiKey { get; set; }
        public bool UseMockData { get; set; }
    }
}
