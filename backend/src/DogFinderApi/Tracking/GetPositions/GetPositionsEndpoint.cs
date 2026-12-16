using System.Net;
using DogFinderApi.Data;
using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

internal static class GetPositionsEndpoint
{
    internal static void MapGetPositions(this WebApplication app) =>
        app.MapGet("/api/trackers/{trackerId}/positions", Handle).WithName("getTrackerPositions");

    private static async Task<IResult> Handle(string trackerId, HttpContext context,
        IConfiguration configuration, IDataProtectionProvider provider, DogFinderDbContext db,
        CancellationToken cancellationToken)
    {
        var remote = context.Connection.RemoteIpAddress;
        var owner = configuration["LocalOwner:OwnerId"];
        if (remote is null || !IPAddress.IsLoopback(remote) || string.IsNullOrWhiteSpace(owner))
        {
            return Unavailable();
        }

        try
        {
            var request = TrackingInput.ValidId(trackerId)
                ? HistoryRequest.Parse(context.Request.Query, trackerId, provider) : null;
            if (request is null)
            {
                return Results.Problem(statusCode: 400, title: "Validation failed");
            }

            var page = await ReadHistory.Execute(db, trackerId, owner, request, cancellationToken);
            return page is null ? Unavailable() : Results.Ok(page);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 500, title: "Unexpected server error");
        }
    }

    private static IResult Unavailable() => Results.Problem(statusCode: 404, title: "Tracker unavailable");
}
