using DogFinderApi.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tracking.GetTrackers;

public sealed record TrackerSummary(string Id);
public sealed record GetTrackers(Guid UserId) : IRequest<TrackerSummary[]>;

public sealed class GetTrackersHandler(DogFinderDbContext db) : IRequestHandler<GetTrackers, TrackerSummary[]>
{
    public async Task<TrackerSummary[]> Handle(GetTrackers request, CancellationToken cancellationToken)
    {
        return await db.TrackerAssignments.AsNoTracking()
            .Where(assignment => assignment.UserId == request.UserId)
            .OrderBy(assignment => assignment.TrackerId)
            .Select(assignment => new TrackerSummary(assignment.TrackerId))
            .ToArrayAsync(cancellationToken);
    }
}
