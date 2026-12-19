using System.Globalization;

namespace DogFinderApi.Tracking;

public static class UtcTimestampParser
{
    private static readonly string[] UtcFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    public static bool TryParse(string? text, out DateTimeOffset instant)
    {
        instant = default;
        return !string.IsNullOrEmpty(text) && !text.EndsWith(".Z", StringComparison.Ordinal) &&
            DateTimeOffset.TryParseExact(text, UtcFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out instant);
    }
}
