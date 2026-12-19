using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using DogFinderApi.Tracking;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace DogFinderApi.Tracking.CreatePosition;

[Route("api/trackers/{trackerId}/positions")]
public sealed class CreatePositionController(ISender sender, CreatePositionValidator validator, IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    [HttpPost(Name = "createTrackerPosition")]
    public async Task<IResult> Create(string trackerId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment()) return Results.NotFound();
        var remote = HttpContext.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote))
        {
            return Unavailable();
        }

        if (!TrackingInput.ValidId(trackerId))
        {
            return Invalid();
        }

        var owner = configuration["LocalDevice:OwnerId"];
        if (string.IsNullOrWhiteSpace(owner) || configuration["LocalDevice:TrackerId"] != trackerId)
        {
            return Unavailable();
        }

        try
        {
            var request = Request;
            if (!request.HasJsonContentType())
            {
                return Invalid();
            }

            var measurement = await ReadMeasurement(request, cancellationToken);
            if (measurement is null)
            {
                return Invalid();
            }

            return await sender.Send(new StorePosition(trackerId, owner, measurement), cancellationToken) switch
            {
                StoreResult.Created => Results.StatusCode(StatusCodes.Status201Created),
                StoreResult.Retry => Results.Ok(),
                StoreResult.Conflict => Results.Problem(statusCode: 409, title: "Conflicting measurement"),
                _ => Unavailable()
            };
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 500, title: "Unexpected server error");
        }
    }

    private async Task<Measurement?> ReadMeasurement(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var input = await JsonSerializer.DeserializeAsync<CreatePositionRequest>(
                request.Body, JsonOptions, cancellationToken);
            if (input is null || !validator.Validate(input).IsValid) return null;
            TrackingInput.TryUtc(input.RecordedAt, out var instant);
            return new Measurement(input.Latitude, input.Longitude, instant, input.Speed);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (BadHttpRequestException)
        {
            return null;
        }
    }

    private static IResult Invalid() => Results.Problem(statusCode: 400, title: "Validation failed");
    private static IResult Unavailable() => Results.Problem(statusCode: 404, title: "Tracker unavailable");
}
