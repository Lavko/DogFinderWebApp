using System.Net;
using System.Text;
using System.Text.Json;
using DogFinderApi.Tracking;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tests;

public sealed class CreatePositionTests(TrackingDatabase server) : IClassFixture<TrackingDatabase>, IAsyncLifetime
{
    private const string Path = "/api/trackers/TRK-001/positions";
    private const string Fix = """{"latitude":0,"longitude":0,"recordedAt":"2026-01-01T10:00:00.1234567Z"}""";
    private readonly string _database = $"Ingest_{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> _factory = new();

    public async Task InitializeAsync()
    {
        await using var db = server.CreateContext(_database);
        await db.Database.MigrateAsync();
        db.Trackers.AddRange(new Tracker { Id = "TRK-001", LocalDeviceOwnerId = "first" },
            new Tracker { Id = "TRK-002", LocalDeviceOwnerId = "second" });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    private HttpClient Client(string tracker = "TRK-001", string owner = "first",
        string environment = "Development", bool local = true, string? database = null)
    {
        using var db = server.CreateContext(database ?? _database);
        var api = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment)
            .UseSetting("ConnectionStrings:DogFinder", db.Database.GetConnectionString())
            .UseSetting("LocalDevice:TrackerId", tracker)
            .UseSetting("LocalDevice:OwnerId", owner));
        var handler = api.Server.CreateHandler(context =>
            context.Connection.RemoteIpAddress = local ? IPAddress.Loopback : IPAddress.Parse("192.0.2.1"));
        return new HttpClient(handler) { BaseAddress = api.Server.BaseAddress };
    }

    private static async Task<int> Post(HttpClient client, string body = Fix, string path = Path)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(path, content);
        var result = await response.Content.ReadAsStringAsync();
        var status = (int)response.StatusCode;
        if (response.IsSuccessStatusCode)
        {
            Assert.Empty(result);
        }
        else
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            using var json = JsonDocument.Parse(result);
            Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
            Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("title").GetString()));
            Assert.DoesNotContain("latitude", result);
            Assert.DoesNotContain("longitude", result);
        }
        return status;
    }

    [Fact]
    public async Task RetriesAndConflictsPreserveOriginalAndDelayedFixesRemainDistinct()
    {
        using var client = Client();
        Assert.Equal(201, await Post(client));
        await using var db = server.CreateContext(_database);
        var original = await db.Positions.AsNoTracking().SingleAsync();
        Assert.Null(original.Speed);
        Assert.Equal(TimeSpan.Zero, original.CreatedAt.Offset);
        Assert.Equal(200, await Post(client, Fix.Replace("}", ""","speed":null}""")));
        Assert.Equal(409, await Post(client, Fix.Replace("}", ""","speed":0}""")));
        Assert.Equal(409, await Post(client, Fix.Replace("latitude\":0", "latitude\":1")));
        var stored = await db.Positions.AsNoTracking().SingleAsync();
        Assert.Equal(original.CreatedAt, stored.CreatedAt);
        Assert.Equal(original.RecordedAt, stored.RecordedAt);
        Assert.Equal(original.Id, stored.Id);
        Assert.Equal(0, stored.Latitude);
        Assert.Null(stored.Speed);

        Assert.Equal(201, await Post(client,
            """{"latitude":-90,"longitude":180,"speed":0,"recordedAt":"2026-01-01T10:00:00.1234566Z"}"""));
        Assert.Equal(201, await Post(client,
            """{"latitude":90,"longitude":-180,"speed":2.5,"recordedAt":"2026-01-01T10:00:00Z"}"""));
        var route = await db.Positions.AsNoTracking().OrderBy(p => p.RecordedAt).ToArrayAsync();
        Assert.Equal(3, route.Length);
        Assert.Equal(2.5, route[0].Speed);
        Assert.Equal(0, route[1].Speed);
        Assert.Equal(route[1].RecordedAt.AddTicks(1), route[2].RecordedAt);
        Assert.Equal(1234567, route[2].RecordedAt.Ticks % TimeSpan.TicksPerSecond);
    }

    [Fact]
    public async Task ConcurrentSubmissionsHaveOneWinner()
    {
        using var client = Client();
        var other = Fix.Replace("longitude\":0", "longitude\":1");
        var results = await Task.WhenAll(Post(client), Post(client), Post(client, other), Post(client, other));
        Assert.Equal(new[] { 200, 201, 409, 409 }, results.Order());
        await using var db = server.CreateContext(_database);
        var winner = await db.Positions.SingleAsync();
        Assert.Equal(results[0] == 409 ? 1 : 0, winner.Longitude);
    }

    [Fact]
    public async Task InvalidInputDoesNotWrite()
    {
        using var client = Client();
        string[] invalid =
        [
            "", "{", "null", "{}", Fix.Replace("\"latitude\":0,", ""), Fix.Replace("\"latitude\"", "\"Latitude\""), Fix.Replace("\"longitude\":0,", ""),
            """{"latitude":0,"longitude":0}""", Fix.Replace("latitude\":0", "latitude\":-91"),
            Fix.Replace("longitude\":0", "longitude\":181"), Fix.Replace(":0,", ":1e400,"),
            Fix.Replace(":0,", ":\"0\","), Fix.Replace("Z", "+00:00"), Fix.Replace("Z", "8Z"),
            Fix.Replace("Z", ""), Fix.Replace("01-01", "02-30"), Fix.Replace(".1234567", "."),
            Fix.Replace("}", ""","speed":-1}"""), Fix.Replace("}", ""","speed":1e400}"""),
            Fix.Replace("}", ""","createdAt":null}"""), Fix.Replace("}", ""","trackerId":"TRK-002"}"""),
            Fix.Replace("}", ""","latitude":1}""")
        ];
        foreach (var body in invalid)
        {
            Assert.Equal(400, await Post(client, body));
        }
        foreach (var id in new[] { "TRK-001%20", "TRK:001", new string('a', 101) })
        {
            Assert.Equal(400, await Post(client, path: Path.Replace("TRK-001", id)));
        }
        await using var db = server.CreateContext(_database);
        Assert.False(await db.Positions.AnyAsync());
    }

    [Theory]
    [InlineData("text/plain")]
    [InlineData("text/json")]
    public async Task UnsupportedContentTypeReturnsValidationProblem(string mediaType)
    {
        using var client = Client();
        using var content = new StringContent(Fix, Encoding.UTF8, mediaType);
        using var response = await client.PostAsync(Path, content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        await using var db = server.CreateContext(_database);
        Assert.False(await db.Positions.AnyAsync());
    }

    [Fact]
    public async Task DeviceAndOwnerMustMatchAndTrackersHaveIndependentHistories()
    {
        using var first = Client();
        using var second = Client("TRK-002", "second");
        using var reassigned = Client(owner: "second");
        using var missing = Client(tracker: "");
        using var missingOwner = Client(owner: "");
        using var unknown = Client("unknown");
        using var remote = Client(local: false);
        var secondPath = Path.Replace("TRK-001", "TRK-002");
        Assert.Equal(404, await Post(first, path: secondPath));
        Assert.Equal(404, await Post(reassigned));
        Assert.Equal(404, await Post(missing));
        Assert.Equal(404, await Post(missingOwner));
        Assert.Equal(404, await Post(unknown, path: Path.Replace("TRK-001", "unknown")));
        Assert.Equal(404, await Post(remote));
        await using var db = server.CreateContext(_database);
        Assert.False(await db.Positions.AnyAsync());
        Assert.Equal(2, await db.Trackers.CountAsync());
        Assert.Equal(201, await Post(first));
        Assert.Equal(201, await Post(second, path: secondPath));
        Assert.Equal(2, await db.Positions.CountAsync());

        await db.Trackers.Where(t => t.Id == "TRK-001").ExecuteUpdateAsync(
            update => update.SetProperty(t => t.LocalDeviceOwnerId, "second"));
        Assert.Equal(404, await Post(first));
        Assert.Equal(200, await Post(reassigned));
        Assert.Equal(2, await db.Positions.CountAsync());
    }

    [Theory]
    [InlineData("FIRST")]
    [InlineData("first ")]
    public async Task DeviceBindingComparisonIsExact(string owner)
    {
        using var client = Client(owner: owner);
        Assert.Equal(404, await Post(client));
        await using var db = server.CreateContext(_database);
        Assert.False(await db.Positions.AnyAsync());
        Assert.Equal("first", (await db.Trackers.SingleAsync(t => t.Id == "TRK-001")).LocalDeviceOwnerId);
    }

    [Fact]
    public async Task ProductionDoesNotExposeIngestion()
    {
        using var client = Client(environment: "Production");
        using var response = await client.PostAsync(Path, new StringContent(Fix, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task MissingSchemaReturnsGenericProblem()
    {
        using var client = Client(database: "master");
        Assert.Equal(500, await Post(client));
    }
}
