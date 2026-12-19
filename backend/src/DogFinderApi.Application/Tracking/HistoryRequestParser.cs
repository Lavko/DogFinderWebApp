using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

public static class HistoryRequestParser
{
    private static readonly HistoryRangeValidator RangeValidator = new();

    public static HistoryRequest? Parse(IQueryCollection query, string trackerId, IDataProtectionProvider provider)
    {
        var limit = HistoryRangeValidator.MaxLimit;
        if (!TrackingInput.TryUtc(query["from"], out var from) ||
            !TrackingInput.TryUtc(query["to"], out var to) ||
            (query.TryGetValue("limit", out var value) &&
             !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out limit)) ||
            !RangeValidator.Validate(new HistoryRange(from, to, limit)).IsValid)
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
}
