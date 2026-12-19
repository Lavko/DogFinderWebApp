using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.DataProtection;

namespace DogFinderApi.Tracking.GetPositions;

[Authorize]
[Route("api/trackers/{trackerId}/positions")]
public sealed class GetPositionsController(ISender sender, IDataProtectionProvider provider) : ControllerBase
{
    [HttpGet(Name = "getTrackerPositions")]
    public async Task<IResult> Get(string trackerId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Results.Problem(statusCode: 401, title: "Session unavailable");
        if (!TrackingInput.ValidId(trackerId))
            return Results.Problem(statusCode: 400, title: "Validation failed");

        try
        {
            var request = HistoryRequestParser.Parse(Request.Query, trackerId, provider);
            var result = await sender.Send(new ReadHistory(trackerId, userId, request), cancellationToken);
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
