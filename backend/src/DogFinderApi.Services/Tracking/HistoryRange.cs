namespace DogFinderApi.Tracking.GetPositions;

public sealed record HistoryRange(DateTimeOffset From, DateTimeOffset To, int Limit);
