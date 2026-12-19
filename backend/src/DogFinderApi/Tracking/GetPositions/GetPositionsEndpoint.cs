using System.Security.Claims;
using DogFinderApi.Data;
using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

internal static class GetPositionsEndpoint
{
    internal static void MapGetPositions(this WebApplication app) =>
        app.MapGet("/api/trackers/{trackerId}/positions", Handle)
            .WithName("getTrackerPositions").RequireAuthorization();

    private static async Task<IResult> Handle(string trackerId, HttpContext context,
        IDataProtectionProvider provider, DogFinderDbContext db, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Results.Problem(statusCode: 401, title: "Session unavailable");
        if (!TrackingInput.ValidId(trackerId))
            return Results.Problem(statusCode: 400, title: "Validation failed");

        try
        {
            var request = HistoryRequest.Parse(context.Request.Query, trackerId, provider);
            var result = await ReadHistory.Execute(db, trackerId, userId, request, cancellationToken);
            return result.Status switch
            {
                HistoryStatus.Success => Results.Ok(result.Page),
                HistoryStatus.Invalid => Results.Problem(statusCode: 400, title: "Validation failed"),
                _ => Results.Problem(statusCode: 404, title: "Tracker unavailable")
            };
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 500, title: "Unexpected server error");
        }
    }
}
