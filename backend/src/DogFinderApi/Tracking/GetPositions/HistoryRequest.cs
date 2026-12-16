using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

internal sealed record PositionKey(DateTimeOffset RecordedAt, long Id);

internal sealed record HistoryRequest(DateTimeOffset From, DateTimeOffset To, int Limit,
    PositionKey? After, IDataProtector Protector)
{
    private const int MaxLimit = 5000;

    internal static HistoryRequest? Parse(IQueryCollection query, string trackerId, IDataProtectionProvider provider)
    {
        var limit = MaxLimit;
        if (!TrackingInput.TryUtc(query["from"], out var from) ||
            !TrackingInput.TryUtc(query["to"], out var to) ||
            to <= from || to - from > TimeSpan.FromDays(7) ||
            (query.TryGetValue("limit", out var value) &&
             (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out limit) ||
              limit is < 1 or > MaxLimit)))
        {
            return null;
        }

        var protector = provider.CreateProtector("DogFinder.History.v1", trackerId,
            from.Ticks.ToString(CultureInfo.InvariantCulture), to.Ticks.ToString(CultureInfo.InvariantCulture));
        PositionKey? after = null;
        if (query.TryGetValue("cursor", out var cursor))
        {
            if (cursor.Count != 1 || cursor[0] is not { Length: > 0 } token ||
                token.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            {
                return null;
            }

            try
            {
                after = JsonSerializer.Deserialize<PositionKey>(protector.Unprotect(token));
            }
            catch (CryptographicException)
            {
                return null;
            }
        }

        return new HistoryRequest(from, to, limit, after, protector);
    }

    internal string Cursor(PositionKey key) => Protector.Protect(JsonSerializer.Serialize(key));
}
