using System.Data;
using DogFinderApi.Data;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tracking.GetPositions;

internal sealed record PositionDto(double Latitude, double Longitude, DateTime RecordedAt);
internal sealed record PositionPage(PositionDto[] Positions, bool HasRecordedPositions, string? NextCursor);

internal static class ReadHistory
{
    internal static async Task<PositionPage?> Execute(DogFinderDbContext db, string trackerId, string owner,
        HistoryRequest request, CancellationToken cancellationToken)
    {
        // Keep ownership stable until both the page and its history flag have been read.
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var assignedOwner = await db.Trackers.AsNoTracking().Where(t => t.Id == trackerId)
            .Select(t => t.OwnerId).SingleOrDefaultAsync(cancellationToken);
        if (assignedOwner != owner)
        {
            return null;
        }

        var history = db.Positions.AsNoTracking().Where(p => p.TrackerId == trackerId);
        var range = history.Where(p => p.RecordedAt >= request.From && p.RecordedAt < request.To);
        if (request.After is { } key)
        {
            range = range.Where(p => p.RecordedAt > key.RecordedAt ||
                (p.RecordedAt == key.RecordedAt && p.Id > key.Id));
        }

        var rows = await range.OrderBy(p => p.RecordedAt).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.RecordedAt, p.Latitude, p.Longitude })
            .Take(request.Limit + 1).ToListAsync(cancellationToken);
        var hasHistory = rows.Count > 0 || await history.AnyAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        string? cursor = null;
        if (rows.Count > request.Limit)
        {
            var last = rows[request.Limit - 1];
            cursor = request.Cursor(new PositionKey(last.RecordedAt, last.Id));
        }

        var positions = rows.Take(request.Limit)
            .Select(p => new PositionDto(p.Latitude, p.Longitude, p.RecordedAt.UtcDateTime)).ToArray();
        return new PositionPage(positions, hasHistory, cursor);
    }
}
