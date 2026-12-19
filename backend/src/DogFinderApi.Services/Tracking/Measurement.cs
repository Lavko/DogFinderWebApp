namespace DogFinderApi.Tracking.CreatePosition;

public sealed record CreatePositionRequest
{
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    public required string RecordedAt { get; init; }
    public double? Speed { get; init; }
}

public sealed record Measurement(double Latitude, double Longitude, DateTimeOffset RecordedAt, double? Speed);
