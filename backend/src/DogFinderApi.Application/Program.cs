using DogFinderApi.Authentication;
using DogFinderApi.Authentication.Validations;
using DogFinderApi.Tracking;
using DogFinderApi.Tracking.CreatePosition;
using DogFinderApi.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<DogFinderDbContext>((services, options) =>
{
    var connection = services.GetRequiredService<IConfiguration>().GetConnectionString("DogFinder");
    if (string.IsNullOrWhiteSpace(connection))
    {
        throw new InvalidOperationException("Set ConnectionStrings:DogFinder before starting the API.");
    }

    options.UseSqlServer(connection);
});

builder.Services.AddDataProtection();
builder.Services.AddControllers();
builder.Services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<StorePosition>());
builder.Services.AddScoped<CreatePositionValidator>();
builder.Services.AddScoped<CredentialsValidator>();
builder.AddAccountAuthentication();

var app = builder.Build();
app.UseAccountAuthentication();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<DogFinderDbContext>();
    if (!await db.Database.CanConnectAsync(app.Lifetime.ApplicationStopping))
    {
        throw new InvalidOperationException("Cannot connect to the local DogFinder database.");
    }

    app.Logger.LogInformation("DogFinder database connection verified.");
}

app.MapControllers();

await app.RunAsync();

public partial class Program;
