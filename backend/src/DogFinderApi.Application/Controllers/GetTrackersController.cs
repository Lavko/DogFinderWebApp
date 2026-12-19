using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DogFinderApi.Tracking.GetTrackers;

[Authorize]
[Route("api/trackers")]
public sealed class GetTrackersController(ISender sender) : ControllerBase
{
    [HttpGet(Name = "getAssignedTrackers")]
    public async Task<IResult> Get(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Results.Problem(statusCode: 401, title: "Session unavailable");

        try
        {
            var trackers = await sender.Send(new GetTrackersQuery(userId), cancellationToken);
            return Results.Ok(trackers);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 500, title: "Unexpected server error");
        }
    }
}
