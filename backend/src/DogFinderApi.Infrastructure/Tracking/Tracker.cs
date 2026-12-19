namespace DogFinderApi.Tracking;

public sealed class Tracker
{
    public required string Id { get; init; }
    public string? LocalDeviceOwnerId { get; init; }
}
