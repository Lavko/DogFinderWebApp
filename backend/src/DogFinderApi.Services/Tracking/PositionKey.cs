namespace DogFinderApi.Tracking.GetPositions;

public sealed record PositionKey(DateTimeOffset RecordedAt, long Id);
