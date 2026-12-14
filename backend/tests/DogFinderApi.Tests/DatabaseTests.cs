using DogFinderApi.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace DogFinderApi.Tests;

public class DatabaseTests
{
    [Fact]
    public async Task ApiConnectsToIsolatedSqlServer()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await using var sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
        await sql.StartAsync(timeout.Token);

        await using var factory = CreateApi(sql.GetConnectionString());
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DogFinderDbContext>();

        Assert.True(await db.Database.CanConnectAsync(timeout.Token));
    }

    [Fact]
    public async Task DevelopmentStartupRejectsMissingConnectionString()
    {
        await using var factory = CreateApi(string.Empty);
        var error = Assert.Throws<InvalidOperationException>(() => factory.Services);
        Assert.Contains("ConnectionStrings:DogFinder", error.Message);
    }

    private static WebApplicationFactory<Program> CreateApi(string connection) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:DogFinder", connection));
}
