using System.Net;
using System.Text.Json;
using DogFinderApi.Tracking;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Tests;

public sealed class GetPositionsTests(TrackingDatabase server) : IClassFixture<TrackingDatabase>, IAsyncLifetime
{
    private const string Range = "from=2026-01-01T00:00:00Z&to=2026-01-08T00:00:00Z";
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly string _database = $"Read_{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> _factory = new();

    public async Task InitializeAsync()
    {
        await using var db = server.CreateContext(_database);
        await db.Database.MigrateAsync();
        db.Trackers.AddRange(new Tracker { Id = "A", OwnerId = "first" },
            new Tracker { Id = "B", OwnerId = "first" }, new Tracker { Id = "C", OwnerId = "second" });
        db.Positions.Add(Fix("C", Start));
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    private static Position Fix(string tracker, DateTimeOffset time) => new()
    {
        TrackerId = tracker, RecordedAt = time, Latitude = 1.25, Longitude = -2.5, Speed = 3
    };

    private HttpClient Client(string owner = "first", string environment = "Development",
        bool local = true, string? database = null)
    {
        using var db = server.CreateContext(database ?? _database);
        var api = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment)
            .UseSetting("ConnectionStrings:DogFinder", db.Database.GetConnectionString())
            .UseSetting("LocalOwner:OwnerId", owner));
        var handler = api.Server.CreateHandler(context =>
            context.Connection.RemoteIpAddress = local ? IPAddress.Loopback : IPAddress.Parse("192.0.2.1"));
        return new HttpClient(handler) { BaseAddress = api.Server.BaseAddress };
    }

    private static async Task<JsonElement> Get(HttpClient client, string query = Range, string id = "A", int status = 200)
    {
        using var response = await client.GetAsync($"/api/trackers/{id}/positions?{query}");
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(status == 200 ? "application/json" : "application/problem+json",
            response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var body = document.RootElement;
        if (status == 200)
        {
            Assert.Equal(3, body.EnumerateObject().Count());
            if (body.GetProperty("positions").GetArrayLength() > 0)
            {
                Assert.True(body.GetProperty("hasRecordedPositions").GetBoolean());
            }
            Assert.True(body.GetProperty("nextCursor").ValueKind is JsonValueKind.Null or JsonValueKind.String);
        }
        else
        {
            Assert.Equal(status, body.GetProperty("status").GetInt32());
            Assert.False(string.IsNullOrEmpty(body.GetProperty("title").GetString()));
            Assert.DoesNotContain("1.25", body.GetRawText());
            Assert.DoesNotContain("-2.5", body.GetRawText());
        }
        return body.Clone();
    }

    [Fact]
    public async Task HistoryFlagIsTrackerSpecificAndRangeIsHalfOpen()
    {
        using var client = Client();
        await using var db = server.CreateContext(_database);
        db.Positions.AddRange(Fix("A", Start.AddTicks(-1)), Fix("A", Start.AddDays(7)));
        await db.SaveChangesAsync();
        foreach (var id in new[] { "A", "B" })
        {
            var empty = await Get(client, id: id);
            Assert.Empty(empty.GetProperty("positions").EnumerateArray());
            Assert.Equal(id == "A", empty.GetProperty("hasRecordedPositions").GetBoolean());
            Assert.Null(empty.GetProperty("nextCursor").GetString());
        }

        db.Positions.Add(Fix("A", Start));
        await db.SaveChangesAsync();
        var page = await Get(client);
        var point = Assert.Single(page.GetProperty("positions").EnumerateArray());
        Assert.Equal(3, point.EnumerateObject().Count());
        Assert.Equal(1.25, point.GetProperty("latitude").GetDouble());
        Assert.Equal(-2.5, point.GetProperty("longitude").GetDouble());
        Assert.Equal("2026-01-01T00:00:00Z", point.GetProperty("recordedAt").GetString());
        Assert.Null(page.GetProperty("nextCursor").GetString());
    }

    [Fact]
    public async Task DelayedFixesPageInDeviceOrderAndCursorCannotChangeScope()
    {
        using var client = Client();
        await using var db = server.CreateContext(_database);
        foreach (var tick in new[] { 4, 2, 1, 5, 3 })
        {
            db.Positions.Add(Fix("A", Start.AddTicks(tick)));
            await db.SaveChangesAsync();
        }

        const string query = Range + "&limit=2";
        var times = new List<DateTimeOffset>();
        string? cursor = null;
        string? first = null;
        foreach (var size in new[] { 2, 2, 1 })
        {
            var page = await Get(client, cursor is null ? query : query + "&cursor=" + cursor);
            var positions = page.GetProperty("positions");
            Assert.Equal(size, positions.GetArrayLength());
            times.AddRange(positions.EnumerateArray().Select(p => p.GetProperty("recordedAt").GetDateTimeOffset()));
            cursor = page.GetProperty("nextCursor").GetString();
            first ??= cursor;
        }
        Assert.Null(cursor);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => Start.AddTicks(i)), times);

        Assert.False(string.IsNullOrEmpty(first));
        var next = query + "&cursor=" + first;
        await Get(client, next, "B", 400);
        await Get(client, next.Replace("01-08", "01-07"), status: 400);
        await Get(client, next.Replace("01-01T", "01-02T"), status: 400);
        await Get(client, next + "x", status: 400);
        await Get(client, next + "&cursor=" + first, status: 400);
        await Get(client, next + "%20", status: 400);
        await db.Trackers.Where(t => t.Id == "A").ExecuteUpdateAsync(u => u.SetProperty(t => t.OwnerId, "second"));
        await Get(client, next, status: 404);
    }

    [Fact]
    public async Task DefaultPageStopsAtFiveThousandAndPreservesTheLastFix()
    {
        await using var db = server.CreateContext(_database);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Positions (TrackerId, RecordedAt, Latitude, Longitude)
            SELECT TOP (5001) N'A', DATEADD(second, ROW_NUMBER() OVER (ORDER BY a.object_id, b.object_id), {Start}), 0, 0
            FROM sys.all_objects a CROSS JOIN sys.all_objects b ORDER BY a.object_id, b.object_id
            """);
        using var client = Client();
        var page = await Get(client);
        Assert.Equal(5000, page.GetProperty("positions").GetArrayLength());
        var last = await Get(client, Range + "&limit=1&cursor=" + page.GetProperty("nextCursor").GetString());
        var point = Assert.Single(last.GetProperty("positions").EnumerateArray());
        Assert.Equal(Start.AddSeconds(5001), point.GetProperty("recordedAt").GetDateTimeOffset());
        Assert.Null(last.GetProperty("nextCursor").GetString());
    }

    [Fact]
    public async Task InvalidQueriesReturnBadRequest()
    {
        using var client = Client();
        foreach (var query in new[]
        {
            "", Range.Split('&')[0], Range.Split('&')[1], Range.Replace("01-08", "01-01"),
            Range.Replace("01-01", "01-09"), Range.Replace("08T00:00:00Z", "08T00:00:00.0000001Z"),
            Range.Replace("Z", "%2B00:00"), Range.Replace("Z", ""), Range.Replace("Z", ".12345678Z"),
            Range + "&limit=0", Range + "&limit=5001", Range + "&limit=", Range + "&limit=1&limit=2",
            Range + "&cursor=", Range + "&cursor=invalid!", Range + "&from=2026-01-01T00:00:00Z"
        })
        {
            await Get(client, query, status: 400);
        }
        await Get(client, id: "bad:id", status: 400);
    }

    [Fact]
    public async Task OnlyAssignedLocalOwnerCanReadAndFailuresAreSanitized()
    {
        using var client = Client();
        using var missing = Client(owner: "");
        using var remote = Client(local: false);
        using var production = Client(environment: "Production");
        using var broken = Client(database: "master");
        var unknown = await Get(client, id: "unknown", status: 404);
        var denied = await Get(client, id: "C", status: 404);
        Assert.Equal(unknown.GetProperty("title").GetString(), denied.GetProperty("title").GetString());
        await Get(missing, status: 404);
        await Get(remote, status: 404);
        await Get(broken, status: 500);
        using var response = await production.GetAsync("/api/trackers/A/positions?" + Range);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
