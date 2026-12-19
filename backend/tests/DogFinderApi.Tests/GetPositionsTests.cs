using System.Net;
using System.Text.Json;
using DogFinderApi.Tracking;
using DogFinderApi.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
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
    private WebApplicationFactory<Program> _api = null!;
    private const string Password = "synthetic long passphrase";
    private const string First = "first@example.test";
    private const string Second = "second@example.test";
    private const string Admin = "admin@example.test";
    private const string Unassigned = "unassigned@example.test";
    private Guid _first;
    private Guid _second;
    private Guid _admin;

    public async Task InitializeAsync()
    {
        await using var db = server.CreateContext(_database);
        await db.Database.MigrateAsync();
        db.Trackers.AddRange(new Tracker { Id = "A", LocalDeviceOwnerId = "first" },
            new Tracker { Id = "B", LocalDeviceOwnerId = "first" }, new Tracker { Id = "C", LocalDeviceOwnerId = "second" },
            new Tracker { Id = "D" });
        db.Positions.Add(Fix("C", Start));
        await db.SaveChangesAsync();

        _api = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development")
            .UseSetting("ConnectionStrings:DogFinder", db.Database.GetConnectionString()));
        _first = await Register(First);
        _second = await Register(Second);
        _admin = await Register(Admin);
        await Register(Unassigned);
        db.TrackerAssignments.AddRange(
            new TrackerAssignment { UserId = _first, TrackerId = "A" },
            new TrackerAssignment { UserId = _first, TrackerId = "B" },
            new TrackerAssignment { UserId = _second, TrackerId = "C" });
        await db.SaveChangesAsync();

        using var scope = _api.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.True((await roles.CreateAsync(new IdentityRole<Guid>("Admin") { Id = Guid.NewGuid() })).Succeeded);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await users.AddToRoleAsync((await users.FindByIdAsync(_admin.ToString()))!, "Admin")).Succeeded);
    }

    public Task DisposeAsync() => _factory.DisposeAsync().AsTask();

    private static Position Fix(string tracker, DateTimeOffset time) => new()
    {
        TrackerId = tracker, RecordedAt = time, Latitude = 1.25, Longitude = -2.5, Speed = 3
    };

    private AuthClient Anonymous(bool local = true, WebApplicationFactory<Program>? api = null)
    {
        var handler = (api ?? _api).Server.CreateHandler(context =>
            context.Connection.RemoteIpAddress = local ? IPAddress.Loopback : IPAddress.Parse("192.0.2.1"));
        return new AuthClient(handler);
    }

    private async Task<Guid> Register(string email)
    {
        using var client = Anonymous();
        Assert.Equal(HttpStatusCode.Created, (await client.Post("/api/auth/register", new { email, password = Password })).StatusCode);
        return (await client.Session()).GetProperty("id").GetGuid();
    }

    private async Task<AuthClient> Client(string email = First, WebApplicationFactory<Program>? api = null)
    {
        var client = Anonymous(api: api);
        Assert.Equal(HttpStatusCode.OK, (await client.Post("/api/auth/login", new { email, password = Password })).StatusCode);
        return client;
    }

    private static async Task<string[]> List(AuthClient client, int status = 200)
    {
        using var response = await client.Http.GetAsync("/api/trackers");
        Assert.Equal(status, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        if (status != 200)
        {
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            return [];
        }
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.EnumerateArray().Select(tracker =>
        {
            Assert.Single(tracker.EnumerateObject());
            return tracker.GetProperty("id").GetString()!;
        }).ToArray();
    }

    private static async Task<JsonElement> Get(AuthClient client, string query = Range, string id = "A", int status = 200)
    {
        using var response = await client.Http.GetAsync($"/api/trackers/{id}/positions?{query}");
        Assert.Equal(status, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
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
        using var client = await Client();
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
        using var client = await Client();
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
        await db.TrackerAssignments.Where(assignment => assignment.UserId == _first && assignment.TrackerId == "A")
            .ExecuteDeleteAsync();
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
        using var client = await Client();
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
        using var client = await Client();
        foreach (var query in new[]
        {
            "", Range.Split('&')[0], Range.Split('&')[1], Range.Replace("01-08", "01-01"),
            Range.Replace("01-01", "01-09"), Range.Replace("08T00:00:00Z", "08T00:00:00.0000001Z"),
            Range.Replace("Z", "%2B00:00"), Range.Replace("Z", ""), Range.Replace("Z", ".12345678Z"),
            Range + "&limit=0", Range + "&limit=5001", Range + "&limit=", Range + "&limit=1&limit=2",
            Range + "&cursor=", Range + "&cursor=invalid!", Range + "&from=2026-01-01T00:00:00Z",
            Range.Replace("from=", "from[0]="), Range.Replace("from=", "from=%20")
        })
        {
            await Get(client, query, status: 400);
        }
        await Get(client, id: "bad:id", status: 400);
    }

    [Fact]
    public async Task CurrentAssignmentsAndMissingTrackersAreScopedToTheAuthenticatedUser()
    {
        using var first = await Client();
        using var second = await Client(Second);
        using var admin = await Client(Admin);
        using var empty = await Client(Unassigned);
        using var anonymous = Anonymous();
        using var remote = Anonymous(local: false);

        Assert.Equal(new[] { "A", "B" }, await List(first));
        Assert.Equal(new[] { "C" }, await List(second));
        Assert.Empty(await List(admin));
        Assert.Empty(await List(empty));
        await List(anonymous, 401);
        await List(remote, 404);
        await Get(anonymous, status: 401);
        await Get(remote, status: 404);
        var unknown = await Get(first, id: "unknown", status: 404);
        foreach (var id in new[] { "C", "D" })
        {
            var denied = await Get(first, id: id, status: 404);
            Assert.Equal(unknown.GetProperty("title").GetString(), denied.GetProperty("title").GetString());
            Assert.Equal(unknown.GetProperty("status").GetInt32(), denied.GetProperty("status").GetInt32());
            // A malformed cursor cannot leak a different response for a foreign tracker.
            await Get(first, Range + "&cursor=invalid!", id, 404);
        }
        await Get(admin, id: "A", status: 404);
        Assert.True((await Get(second, id: "C")).GetProperty("hasRecordedPositions").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await first.Post("/api/auth/logout", null)).StatusCode);
        await List(first, 401);
        await Get(first, status: 401);
    }

    [Fact]
    public async Task ProductionReadsRequireHttpsAndTheSameMembership()
    {
        await using var db = server.CreateContext(_database);
        using var production = _factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production")
            .UseSetting("ConnectionStrings:DogFinder", db.Database.GetConnectionString()));
        using var anonymous = Anonymous(api: production);
        await Get(anonymous, status: 401);
        await List(anonymous, 401);
        using var client = await Client(api: production);
        Assert.Equal(new[] { "A", "B" }, await List(client));
        await Get(client);
        await Get(client, id: "C", status: 404);
        using var insecure = await client.Http.GetAsync("http://localhost/api/trackers");
        Assert.Equal(HttpStatusCode.BadRequest, insecure.StatusCode);
    }

    [Fact]
    public async Task SharingAndRegrantExposeFullHistoryWhileRevocationDeniesExistingCursor()
    {
        using var first = await Client();
        using var second = await Client(Second);
        using var admin = await Client(Admin);
        await using var db = server.CreateContext(_database);
        db.Positions.AddRange(Fix("A", Start.AddTicks(3)), Fix("A", Start.AddTicks(1)));
        await db.SaveChangesAsync();

        await Get(second, status: 404);
        await Get(admin, status: 404);
        db.TrackerAssignments.AddRange(new TrackerAssignment { UserId = _second, TrackerId = "A" },
            new TrackerAssignment { UserId = _admin, TrackerId = "A" });
        await db.SaveChangesAsync();

        Assert.Equal(new[] { "A", "C" }, await List(second));
        Assert.Equal(new[] { "A" }, await List(admin));
        var page = await Get(second, Range + "&limit=1");
        var cursor = page.GetProperty("nextCursor").GetString();
        Assert.NotNull(cursor);
        Assert.Equal(Start.AddTicks(1), page.GetProperty("positions")[0].GetProperty("recordedAt").GetDateTimeOffset());

        await db.TrackerAssignments.Where(assignment => assignment.UserId == _second && assignment.TrackerId == "A")
            .ExecuteDeleteAsync();
        Assert.Equal(new[] { "C" }, await List(second));
        await Get(second, Range + "&limit=1&cursor=" + cursor, status: 404);
        Assert.Equal(2, (await Get(first)).GetProperty("positions").GetArrayLength());
        Assert.Equal(2, (await Get(admin)).GetProperty("positions").GetArrayLength());

        db.ChangeTracker.Clear();
        db.TrackerAssignments.Add(new TrackerAssignment { UserId = _second, TrackerId = "A" });
        db.Positions.Add(Fix("A", Start.AddTicks(2)));
        await db.SaveChangesAsync();
        var all = await Get(second);
        Assert.Equal(new[] { Start.AddTicks(1), Start.AddTicks(2), Start.AddTicks(3) },
            all.GetProperty("positions").EnumerateArray().Select(point => point.GetProperty("recordedAt").GetDateTimeOffset()));
        Assert.Equal(3, (await Get(first)).GetProperty("positions").GetArrayLength());
    }
}
