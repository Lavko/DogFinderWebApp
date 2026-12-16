using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using DogFinderApi.Data;

namespace DogFinderApi.Tracking.CreatePosition;

internal static class CreatePositionEndpoint
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static void MapCreatePosition(this WebApplication app) =>
        app.MapPost("/api/trackers/{trackerId}/positions", Handle).WithName("createTrackerPosition");

    private static async Task<IResult> Handle(string trackerId, HttpContext context,
        IConfiguration configuration, DogFinderDbContext db, CancellationToken cancellationToken)
    {
        var remote = context.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote))
        {
            return Unavailable();
        }

        if (trackerId.Length is < 1 or > 100 ||
            trackerId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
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
            var request = context.Request;
            if (!request.HasJsonContentType())
            {
                return Invalid();
            }

            var measurement = await ReadMeasurement(request, cancellationToken);
            if (measurement is null)
            {
                return Invalid();
            }

            return await StorePosition.Execute(db, trackerId, owner, measurement, cancellationToken) switch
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

    private static async Task<Measurement?> ReadMeasurement(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var input = await JsonSerializer.DeserializeAsync<CreatePositionRequest>(
                request.Body, JsonOptions, cancellationToken);
            return input?.Validate();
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
