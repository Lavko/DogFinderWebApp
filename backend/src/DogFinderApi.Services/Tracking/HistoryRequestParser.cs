using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

public static class HistoryRequestParser
{
    private static readonly HistoryRangeValidator RangeValidator = new();

    public static HistoryRequest? Parse(HistoryQueryInput query, string trackerId, IDataProtectionProvider provider)
    {
        var limit = HistoryRangeValidator.MaxLimit;
        if (query.From.Length != 1 || !UtcTimestampParser.TryParse(query.From[0], out var from) ||
            query.To.Length != 1 || !UtcTimestampParser.TryParse(query.To[0], out var to) ||
            (query.Limit.Length != 0 && (query.Limit.Length != 1 ||
             !int.TryParse(query.Limit[0], NumberStyles.None, CultureInfo.InvariantCulture, out limit))) ||
            !RangeValidator.Validate(new HistoryRange(from, to, limit)).IsValid)
        {
            return null;
        }

        var protector = provider.CreateProtector("DogFinder.History.v1", trackerId,
            from.Ticks.ToString(CultureInfo.InvariantCulture), to.Ticks.ToString(CultureInfo.InvariantCulture));
        PositionKey? after = null;
        if (query.Cursor.Length != 0)
        {
            if (query.Cursor.Length != 1 || query.Cursor[0] is not { Length: > 0 } token ||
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
}
