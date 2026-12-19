namespace DogFinderApi.Tracking.GetPositions;

public sealed record HistoryResult(HistoryStatus Status, PositionPage? Page = null);
