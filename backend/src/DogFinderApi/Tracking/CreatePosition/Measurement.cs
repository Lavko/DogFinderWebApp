using System.Globalization;

namespace DogFinderApi.Tracking.CreatePosition;

internal sealed record CreatePositionRequest
{
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    public required string RecordedAt { get; init; }
    public double? Speed { get; init; }

    private static readonly string[] UtcFormats = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    internal Measurement? Validate()
    {
        if (Latitude is not (>= -90 and <= 90) || Longitude is not (>= -180 and <= 180) ||
            Speed is double speed && (!double.IsFinite(speed) || speed < 0) ||
            string.IsNullOrEmpty(RecordedAt) || RecordedAt.EndsWith(".Z", StringComparison.Ordinal) ||
            !DateTimeOffset.TryParseExact(RecordedAt, UtcFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var instant))
        {
            return null;
        }

        return new Measurement(Latitude, Longitude, instant, Speed);
    }
}

internal sealed record Measurement(double Latitude, double Longitude, DateTimeOffset RecordedAt, double? Speed);
