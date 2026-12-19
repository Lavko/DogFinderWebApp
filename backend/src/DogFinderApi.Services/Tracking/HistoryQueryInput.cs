namespace DogFinderApi.Tracking.GetPositions;

public sealed record HistoryQueryInput(string?[] From, string?[] To, string?[] Limit, string?[] Cursor);
