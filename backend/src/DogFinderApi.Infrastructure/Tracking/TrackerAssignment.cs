namespace DogFinderApi.Tracking;

public sealed class TrackerAssignment
{
    public Guid UserId { get; init; }
    public required string TrackerId { get; init; }
}
