using System.Globalization;
using System.Text.Json;

namespace GarminStats;

internal static class JsonHelp
{
    public static JsonElement? Prop(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) &&
                value.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
            {
                return value;
            }
        }

        return null;
    }

    public static string? Text(JsonElement element, params string[] names)
    {
        var value = Prop(element, names);
        if (value is null)
        {
            return null;
        }

        return value.Value.ValueKind switch
        {
            JsonValueKind.String => NullIfEmpty(value.Value.GetString()),
            JsonValueKind.Number => value.Value.GetRawText(),
            _ => null,
        };
    }

    public static double? Number(JsonElement element, params string[] names)
    {
        var value = Prop(element, names);
        if (value is null)
        {
            return null;
        }

        if (value.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetDouble(out var number))
        {
            return number;
        }

        if (value.Value.ValueKind == JsonValueKind.String &&
            double.TryParse(value.Value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }

        return null;
    }

    public static int? Int(JsonElement element, params string[] names)
    {
        var number = Number(element, names);
        if (number is null)
        {
            return null;
        }

        return (int)Math.Round(number.Value);
    }

    public static JsonElement? Object(JsonElement element, params string[] names)
    {
        var value = Prop(element, names);
        return value is { ValueKind: JsonValueKind.Object } ? value : null;
    }

    public static IEnumerable<JsonElement> ArrayOrSelf(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                yield return item;
            }

            yield break;
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        foreach (var name in new[] { "activityList", "activities", "items", "data" })
        {
            if (root.TryGetProperty(name, out var nested) && nested.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in nested.EnumerateArray())
                {
                    yield return item;
                }

                yield break;
            }
        }
    }

    public static DateTime? ParseLocalDateTime(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var formats = new[]
        {
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss.f",
            "yyyy-MM-ddTHH:mm:ss.fff",
            "yyyy-MM-dd HH:mm:ss.f",
            "yyyy-MM-dd",
        };

        if (DateTime.TryParseExact(
                text.Trim(),
                formats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var exact))
        {
            return DateTime.SpecifyKind(exact, DateTimeKind.Unspecified);
        }

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return DateTime.SpecifyKind(parsed, DateTimeKind.Unspecified);
        }

        return null;
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
