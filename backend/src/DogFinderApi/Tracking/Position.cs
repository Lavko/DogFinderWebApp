namespace DogFinderApi.Tracking;

public sealed class Position
{
    public long Id { get; private set; }
    public required string TrackerId { get; init; }
    public required double Latitude { get; init; }
    public required double Longitude { get; init; }
    public double? Speed { get; init; }
    public required DateTimeOffset RecordedAt { get; init; }
    public DateTimeOffset CreatedAt { get; private set; }
}
