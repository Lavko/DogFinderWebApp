using DogFinderApi.Authentication;
using DogFinderApi.Authentication.Validations;
using DogFinderApi.Tracking;
using DogFinderApi.Tracking.CreatePosition;
using DogFinderApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Text.Json.Serialization;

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
builder.Services.AddControllers(options =>
{
    foreach (var filter in options.Filters.OfType<UnsupportedContentTypeFilter>().ToArray())
        options.Filters.Remove(filter);
    foreach (var formatter in options.InputFormatters.OfType<SystemTextJsonInputFormatter>())
        formatter.SupportedMediaTypes.Remove("text/json");
}).AddJsonOptions(options =>
{
    var json = options.JsonSerializerOptions;
    json.AllowDuplicateProperties = false;
    json.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    json.PropertyNameCaseInsensitive = false;
    json.NumberHandling = JsonNumberHandling.Strict;
    options.AllowInputFormatterExceptionMessages = false;
});
builder.Services.AddMediatR(config => config.RegisterServicesFromAssemblyContaining<CreatePositionCommand>());
builder.Services.AddScoped<CreatePositionValidator>();
builder.Services.AddScoped<TrackerIdValidator>();
builder.Services.AddScoped<CredentialRequestFilter>();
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
