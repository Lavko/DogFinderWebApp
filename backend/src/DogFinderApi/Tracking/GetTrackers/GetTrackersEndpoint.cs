using System.Security.Claims;
using DogFinderApi.Data;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tracking.GetTrackers;

internal sealed record TrackerSummary(string Id);

internal static class GetTrackersEndpoint
{
    internal static void MapGetTrackers(this WebApplication app) =>
        app.MapGet("/api/trackers", Handle).WithName("getAssignedTrackers").RequireAuthorization();

    private static async Task<IResult> Handle(HttpContext context, DogFinderDbContext db,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Results.Problem(statusCode: 401, title: "Session unavailable");

        try
        {
            var trackers = await db.TrackerAssignments.AsNoTracking()
                .Where(assignment => assignment.UserId == userId)
                .OrderBy(assignment => assignment.TrackerId)
                .Select(assignment => new TrackerSummary(assignment.TrackerId))
                .ToArrayAsync(cancellationToken);
            return Results.Ok(trackers);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 500, title: "Unexpected server error");
        }
    }
}
