using DogFinderApi.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DogFinderApi.Tracking.CreatePosition;

public sealed record CreatePositionCommand(string TrackerId, bool IsLoopback, CreatePositionRequest? Input)
    : IRequest<CreatePositionResult>;

public sealed class CreatePositionCommandHandler(DogFinderDbContext db, IHostEnvironment environment,
    IConfiguration configuration, TrackerIdValidator trackerIdValidator, CreatePositionValidator validator)
    : IRequestHandler<CreatePositionCommand, CreatePositionResult>
{
    public async Task<CreatePositionResult> Handle(CreatePositionCommand request, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment()) return CreatePositionResult.Disabled;
        if (!request.IsLoopback) return CreatePositionResult.Unavailable;
        if (!trackerIdValidator.Validate(request.TrackerId).IsValid) return CreatePositionResult.Invalid;
        var owner = configuration["LocalDevice:OwnerId"];
        if (string.IsNullOrWhiteSpace(owner) || configuration["LocalDevice:TrackerId"] != request.TrackerId)
            return CreatePositionResult.Unavailable;
        var fix = request.Input;
        if (fix is null || !validator.Validate(fix).IsValid || !UtcTimestampParser.TryParse(fix.RecordedAt, out var recordedAt))
            return CreatePositionResult.Invalid;

        return await Store(request.TrackerId, owner, fix, recordedAt, cancellationToken);
    }

    private async Task<CreatePositionResult> Store(string trackerId, string owner, CreatePositionRequest fix,
        DateTimeOffset recordedAt, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Keep the local device binding stable and serialize submissions for this tracker until commit.
        await db.Trackers.Where(t => t.Id == trackerId).ExecuteUpdateAsync(
            update => update.SetProperty(t => t.LocalDeviceOwnerId, t => t.LocalDeviceOwnerId), cancellationToken);
        var tracker = await db.Trackers.AsNoTracking().SingleOrDefaultAsync(t => t.Id == trackerId, cancellationToken);
        if (tracker is null || tracker.LocalDeviceOwnerId != owner)
        {
            return CreatePositionResult.Unavailable;
        }

        var original = await db.Positions.AsNoTracking()
            .SingleOrDefaultAsync(p => p.TrackerId == trackerId && p.RecordedAt == recordedAt, cancellationToken);
        if (original is not null)
        {
            return original.Latitude == fix.Latitude && original.Longitude == fix.Longitude && original.Speed == fix.Speed
                ? CreatePositionResult.Retry : CreatePositionResult.Conflict;
        }

        db.Positions.Add(new Position
        {
            TrackerId = trackerId,
            Latitude = fix.Latitude,
            Longitude = fix.Longitude,
            RecordedAt = recordedAt,
            Speed = fix.Speed
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CreatePositionResult.Created;
    }
}
