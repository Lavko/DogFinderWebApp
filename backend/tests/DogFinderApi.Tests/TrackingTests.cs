using DogFinderApi.Authentication;
using DogFinderApi.Data;
using DogFinderApi.Tracking;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.MsSql;

namespace DogFinderApi.Tests;

public sealed class TrackingDatabase : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async Task InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await _sql.StartAsync(timeout.Token);
    }

    public Task DisposeAsync() => _sql.DisposeAsync().AsTask();

    public DogFinderDbContext CreateContext(string database)
    {
        var connection = new SqlConnectionStringBuilder(_sql.GetConnectionString()) { InitialCatalog = database };
        return new DogFinderDbContext(new DbContextOptionsBuilder<DogFinderDbContext>()
            .UseSqlServer(connection.ConnectionString, options => options.CommandTimeout(120)).Options);
    }
}

public sealed class TrackingTests(TrackingDatabase server) : IClassFixture<TrackingDatabase>
{
    private static readonly DateTimeOffset Start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        .AddTicks(1234567);

    private static Position Fix(string tracker, DateTimeOffset time) => new()
    {
        TrackerId = tracker, RecordedAt = time, Latitude = 0, Longitude = 0
    };

    [Fact]
    public async Task TrackerIdsUseTheContractAlphabetAndAreCaseSensitive()
    {
        await using var db = server.CreateContext("TrackerIds");
        await db.Database.MigrateAsync();
        db.Trackers.AddRange(new Tracker { Id = "Trk-01_A", LocalDeviceOwnerId = "first" },
            new Tracker { Id = "trk-01_A", LocalDeviceOwnerId = "second" });
        await db.SaveChangesAsync();
        Assert.Equal("first", await db.Trackers.Where(t => t.Id == "Trk-01_A")
            .Select(t => t.LocalDeviceOwnerId).SingleAsync());

        db.Trackers.Add(new Tracker { Id = "TRK:001", LocalDeviceOwnerId = "owner" });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains("CK_Trackers_Id", Assert.IsType<SqlException>(error.InnerException).Message);
    }

    [Theory]
    [InlineData("TRK-001 ")]
    [InlineData(" TRK-001")]
    [InlineData("TRK:001")]
    public async Task PositionRequiresExactTrackerId(string invalidId)
    {
        await using var db = server.CreateContext($"ExactTrackerId_{Guid.NewGuid():N}");
        await db.Database.MigrateAsync();
        db.Trackers.AddRange(new Tracker { Id = "TRK-001", LocalDeviceOwnerId = "owner" },
            new Tracker { Id = "TRK-001_ABC", LocalDeviceOwnerId = "owner" });
        db.Positions.AddRange(Fix("TRK-001", Start), Fix("TRK-001_ABC", Start));
        await db.SaveChangesAsync();

        db.Positions.Add(Fix(invalidId, Start.AddTicks(1)));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var sql = Assert.IsType<SqlException>(error.InnerException);
        Assert.Equal(547, sql.Number);
        if (invalidId.EndsWith(' '))
        {
            Assert.Contains("CK_Positions_TrackerId", sql.Message);
        }
        Assert.Equal(2, await db.Positions.CountAsync());
    }

    [Fact]
    public async Task MigrationCreatesEmptySchemaAndCanBeReversed()
    {
        await using var db = server.CreateContext("Rollback");
        await db.Database.MigrateAsync();
        Assert.False(await db.Trackers.AnyAsync());

        db.Trackers.Add(new Tracker { Id = "TRK-001", LocalDeviceOwnerId = "owner" });
        db.Positions.Add(Fix("TRK-001", Start));
        await db.SaveChangesAsync();

        await db.GetService<IMigrator>().MigrateAsync(Migration.InitialDatabase);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.False(await db.Trackers.AnyAsync());
        Assert.False(await db.Positions.AnyAsync());
    }

    [Fact]
    public async Task SharedAssignmentsMigrationPreservesLegacyBindingsAndHistoryWithoutInferredAccess()
    {
        await using var db = server.CreateContext("SharedAssignments");
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("ExactProviderIdentity");
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        db.Users.AddRange(
            new ApplicationUser { Id = first, UserName = first.ToString(), Email = "first@example.test", NormalizedEmail = "FIRST@EXAMPLE.TEST" },
            new ApplicationUser { Id = second, UserName = second.ToString(), Email = "second@example.test", NormalizedEmail = "SECOND@EXAMPLE.TEST" });
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Trackers (Id, OwnerId) VALUES (N'TRK-001', N'local-owner-1'), (N'TRK-002', N'unknown-owner')");
        db.Positions.Add(Fix("TRK-001", Start));
        await db.SaveChangesAsync();

        await migrator.MigrateAsync();
        Assert.Equal("local-owner-1", (await db.Trackers.AsNoTracking().SingleAsync(t => t.Id == "TRK-001")).LocalDeviceOwnerId);
        Assert.Equal("unknown-owner", (await db.Trackers.AsNoTracking().SingleAsync(t => t.Id == "TRK-002")).LocalDeviceOwnerId);
        Assert.Equal(Start, (await db.Positions.AsNoTracking().SingleAsync()).RecordedAt);
        Assert.Empty(await db.TrackerAssignments.ToArrayAsync());

        db.TrackerAssignments.AddRange(
            new TrackerAssignment { UserId = first, TrackerId = "TRK-001" },
            new TrackerAssignment { UserId = second, TrackerId = "TRK-001" },
            new TrackerAssignment { UserId = first, TrackerId = "TRK-002" });
        await db.SaveChangesAsync();
        Assert.Equal(3, await db.TrackerAssignments.CountAsync());
        db.ChangeTracker.Clear();
        db.TrackerAssignments.Add(new TrackerAssignment { UserId = first, TrackerId = "TRK-001" });
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(2627, Assert.IsType<SqlException>(duplicate.InnerException).Number);
        db.ChangeTracker.Clear();
        db.TrackerAssignments.Add(new TrackerAssignment { UserId = second, TrackerId = "TRK-002 " });
        var padded = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(547, Assert.IsType<SqlException>(padded.InnerException).Number);
        db.ChangeTracker.Clear();

        await migrator.MigrateAsync("ExactProviderIdentity");
        Assert.Equal("local-owner-1", await db.Database.SqlQueryRaw<string>("SELECT OwnerId AS [Value] FROM Trackers WHERE Id = N'TRK-001'").SingleAsync());
        Assert.Equal(Start, (await db.Positions.AsNoTracking().SingleAsync()).RecordedAt);
        await migrator.MigrateAsync();
        Assert.Empty(await db.TrackerAssignments.ToArrayAsync());
        db.Trackers.Add(new Tracker { Id = "TRK-NOBINDING" });
        await db.SaveChangesAsync();
        var rollback = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync("ExactProviderIdentity"));
        Assert.Equal(51002, rollback.Number);
        Assert.True(await db.Trackers.AnyAsync(t => t.Id == "TRK-NOBINDING"));
    }

    [Fact]
    public async Task DelayedFixesKeepDevicePrecisionAndDatabaseTimeWithinTrackerScope()
    {
        await using var db = server.CreateContext("History");
        await db.Database.MigrateAsync();
        db.Trackers.AddRange(new Tracker { Id = "TRK-001", LocalDeviceOwnerId = "first" },
            new Tracker { Id = "TRK-002", LocalDeviceOwnerId = "second" });
        var later = Fix("TRK-001", Start.AddTicks(1));
        db.Positions.Add(later);
        await db.SaveChangesAsync();
        Assert.True(await db.Trackers.AnyAsync(t => t.Id == "TRK-002"));
        Assert.False(await db.Positions.AnyAsync(p => p.TrackerId == "TRK-002"));

        const string clockSql = "SELECT SYSDATETIMEOFFSET() AS [Value]";
        var before = await db.Database.SqlQueryRaw<DateTimeOffset>(clockSql).SingleAsync();
        var delayed = Fix("TRK-001", Start);
        db.Positions.AddRange(delayed, Fix("TRK-002", Start));
        db.Entry(delayed).Property(p => p.CreatedAt).CurrentValue = Start;
        await db.SaveChangesAsync();
        var after = await db.Database.SqlQueryRaw<DateTimeOffset>(clockSql).SingleAsync();
        db.ChangeTracker.Clear();

        var history = await db.Positions.AsNoTracking()
            .Where(p => p.TrackerId == "TRK-001" && p.RecordedAt >= Start && p.RecordedAt < Start.AddTicks(2))
            .OrderBy(p => p.RecordedAt).ThenBy(p => p.Id).ToListAsync();

        Assert.Equal(new[] { Start, Start.AddTicks(1) }, history.Select(p => p.RecordedAt));
        Assert.True(history[0].Id > history[1].Id);
        Assert.Null(history[0].Speed);
        Assert.Equal(TimeSpan.Zero, history[0].CreatedAt.Offset);
        Assert.InRange(history[0].CreatedAt, before, after);
        Assert.Equal(delayed.CreatedAt, history[0].CreatedAt);
    }

    [Fact]
    public async Task DuplicateTimestampCannotOverwriteOriginal()
    {
        await using var db = server.CreateContext("Duplicates");
        await db.Database.MigrateAsync();
        db.Trackers.Add(new Tracker { Id = "TRK-001", LocalDeviceOwnerId = "owner" });
        db.Positions.Add(Fix("TRK-001", Start));
        await db.SaveChangesAsync();

        db.Positions.Add(new Position
        {
            TrackerId = "TRK-001", RecordedAt = Start, Latitude = 90, Longitude = -180, Speed = 0
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(2601, Assert.IsType<SqlException>(error.InnerException).Number);
        Assert.Equal(0, (await db.Positions.AsNoTracking().SingleAsync()).Latitude);
    }

    [Theory]
    [InlineData("unknown", 0, 0, 0, 0, "FK_Positions_Trackers_TrackerId")]
    [InlineData("TRK-001", 91, 0, 0, 0, "CK_Positions_Latitude")]
    [InlineData("TRK-001", 0, -181, 0, 0, "CK_Positions_Longitude")]
    [InlineData("TRK-001", 0, 0, -1, 0, "CK_Positions_Speed")]
    [InlineData("TRK-001", 0, 0, 0, 1, "CK_Positions_RecordedAtUtc")]
    public async Task InvalidFixIsRejected(string tracker, double latitude, double longitude,
        double speed, int offsetHours, string constraint)
    {
        await using var db = server.CreateContext($"InvalidFix_{Guid.NewGuid():N}");
        await db.Database.MigrateAsync();
        db.Trackers.Add(new Tracker { Id = "TRK-001", LocalDeviceOwnerId = "owner" });
        await db.SaveChangesAsync();
        db.Positions.Add(new Position
        {
            TrackerId = tracker, Latitude = latitude, Longitude = longitude, Speed = speed,
            RecordedAt = Start.ToOffset(TimeSpan.FromHours(offsetHours))
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Contains(constraint, Assert.IsType<SqlException>(error.InnerException).Message);
        Assert.False(await db.Positions.AnyAsync());
    }
}
