using DogFinderApi.Data;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tracking.CreatePosition;

internal enum StoreResult { Created, Retry, Conflict, Unavailable }

internal static class StorePosition
{
    internal static async Task<StoreResult> Execute(DogFinderDbContext db, string trackerId, string owner,
        Measurement fix, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Keep the local device binding stable and serialize submissions for this tracker until commit.
        var tracker = await db.Trackers
            .FromSql($"SELECT Id, LocalDeviceOwnerId FROM dbo.Trackers WITH (UPDLOCK) WHERE Id = {trackerId}")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (tracker is null || tracker.LocalDeviceOwnerId != owner)
        {
            return StoreResult.Unavailable;
        }

        var original = await db.Positions.AsNoTracking()
            .SingleOrDefaultAsync(p => p.TrackerId == trackerId && p.RecordedAt == fix.RecordedAt, cancellationToken);
        if (original is not null)
        {
            return original.Latitude == fix.Latitude && original.Longitude == fix.Longitude && original.Speed == fix.Speed
                ? StoreResult.Retry : StoreResult.Conflict;
        }

        db.Positions.Add(new Position
        {
            TrackerId = trackerId,
            Latitude = fix.Latitude,
            Longitude = fix.Longitude,
            RecordedAt = fix.RecordedAt,
            Speed = fix.Speed
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return StoreResult.Created;
    }
}
