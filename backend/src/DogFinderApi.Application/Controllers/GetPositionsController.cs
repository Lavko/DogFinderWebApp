using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DogFinderApi.Tracking.GetPositions;

[Authorize]
[Route("api/trackers/{trackerId}/positions")]
public sealed class GetPositionsController(ISender sender) : ControllerBase
{
    [HttpGet(Name = "getTrackerPositions")]
    public async Task<IResult> Get([FromRoute] string trackerId,
        [FromQuery] string?[] from, [FromQuery] string?[] to, [FromQuery] string?[] limit,
        [FromQuery] string?[] cursor, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Results.Problem(statusCode: 401, title: "Session unavailable");

        try
        {
            var request = ModelState.IsValid && !ModelState.Keys.Any(key => key.Contains('['))
                ? new HistoryQueryInput(from, to, limit, cursor) : null;
            var result = await sender.Send(new ReadHistoryQuery(trackerId, userId, request), cancellationToken);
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
