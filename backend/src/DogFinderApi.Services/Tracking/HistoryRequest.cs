using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

public sealed record HistoryRequest(DateTimeOffset From, DateTimeOffset To, int Limit,
    PositionKey? After, IDataProtector Protector);
