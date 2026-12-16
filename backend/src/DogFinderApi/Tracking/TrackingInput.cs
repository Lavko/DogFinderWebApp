using System.Globalization;

namespace DogFinderApi.Tracking;

internal static class TrackingInput
{
    private static readonly string[] UtcFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    internal static bool ValidId(string id) =>
        id.Length is >= 1 and <= 100 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    internal static bool TryUtc(string? text, out DateTimeOffset instant)
    {
        instant = default;
        return !string.IsNullOrEmpty(text) && !text.EndsWith(".Z", StringComparison.Ordinal) &&
            DateTimeOffset.TryParseExact(text, UtcFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out instant);
    }
}
