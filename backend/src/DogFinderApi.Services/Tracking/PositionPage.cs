namespace DogFinderApi.Tracking.GetPositions;

public sealed record PositionPage(PositionDto[] Positions, bool HasRecordedPositions, string? NextCursor);
