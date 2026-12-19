using DogFinderApi.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tracking.GetTrackers;

public sealed record GetTrackersQuery(Guid UserId) : IRequest<TrackerSummary[]>;

public sealed class GetTrackersQueryHandler(DogFinderDbContext db) : IRequestHandler<GetTrackersQuery, TrackerSummary[]>
{
    public async Task<TrackerSummary[]> Handle(GetTrackersQuery request, CancellationToken cancellationToken)
    {
        return await db.TrackerAssignments.AsNoTracking()
            .Where(assignment => assignment.UserId == request.UserId)
            .OrderBy(assignment => assignment.TrackerId)
            .Select(assignment => new TrackerSummary(assignment.TrackerId))
            .ToArrayAsync(cancellationToken);
    }
}
