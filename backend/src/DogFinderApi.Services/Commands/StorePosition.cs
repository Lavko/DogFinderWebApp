using DogFinderApi.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tracking.CreatePosition;

public enum StoreResult { Created, Retry, Conflict, Unavailable }

public sealed record StorePosition(string TrackerId, string Owner, Measurement Fix) : IRequest<StoreResult>;

public sealed class StorePositionHandler(DogFinderDbContext db) : IRequestHandler<StorePosition, StoreResult>
{
    public async Task<StoreResult> Handle(StorePosition request, CancellationToken cancellationToken)
    {
        var (trackerId, owner, fix) = request;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Keep the local device binding stable and serialize submissions for this tracker until commit.
        await db.Trackers.Where(t => t.Id == trackerId).ExecuteUpdateAsync(
            update => update.SetProperty(t => t.LocalDeviceOwnerId, t => t.LocalDeviceOwnerId), cancellationToken);
        var tracker = await db.Trackers.AsNoTracking().SingleOrDefaultAsync(t => t.Id == trackerId, cancellationToken);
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
