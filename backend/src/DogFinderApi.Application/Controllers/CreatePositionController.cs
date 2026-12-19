using System.Net;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace DogFinderApi.Tracking.CreatePosition;

[Route("api/trackers/{trackerId}/positions")]
public sealed class CreatePositionController(ISender sender) : ControllerBase
{
    [HttpPost(Name = "createTrackerPosition")]
    public async Task<IResult> Create([FromRoute] string trackerId, [FromBody] CreatePositionRequest? input,
        CancellationToken cancellationToken)
    {
        var isLoopback = HttpContext.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote);
        try
        {
            var command = new CreatePositionCommand(trackerId, isLoopback, ModelState.IsValid ? input : null);
            return await sender.Send(command, cancellationToken) switch
            {
                CreatePositionResult.Created => Results.StatusCode(StatusCodes.Status201Created),
                CreatePositionResult.Retry => Results.Ok(),
                CreatePositionResult.Conflict => Results.Problem(statusCode: 409, title: "Conflicting measurement"),
                CreatePositionResult.Invalid => Results.Problem(statusCode: 400, title: "Validation failed"),
                CreatePositionResult.Disabled => Results.NotFound(),
                _ => Results.Problem(statusCode: 404, title: "Tracker unavailable")
            };
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 500, title: "Unexpected server error");
        }
    }
}
