using DogFinderApi.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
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
