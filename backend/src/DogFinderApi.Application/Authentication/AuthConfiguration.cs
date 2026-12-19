using System.Net;
using System.Threading.RateLimiting;
using DogFinderApi.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace DogFinderApi.Authentication;

internal static class AuthConfiguration
{
    internal static void AddAccountAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<AuthSession>();
        builder.Services.AddScoped<SessionService>();
        builder.Services.AddScoped<AccountService>();
        builder.Services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 15;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredUniqueChars = 1;
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        }).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<DogFinderDbContext>();

        var securePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        var authentication = builder.Services.AddAuthentication(AuthSession.Scheme)
            .AddCookie(AuthSession.Scheme, options =>
            {
                options.Cookie.Name = AuthSession.Cookie;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = securePolicy;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.Path = "/";
                options.ExpireTimeSpan = SessionService.Lifetime;
                options.SlidingExpiration = false;
                options.Events.OnValidatePrincipal = context =>
                    context.HttpContext.RequestServices.GetRequiredService<AuthSession>().Validate(context);
                options.Events.OnRedirectToLogin = context =>
                    Results.Problem(statusCode: 401, title: "Session unavailable").ExecuteAsync(context.HttpContext);
                options.Events.OnRedirectToAccessDenied = context =>
                    Results.Problem(statusCode: 403, title: "Access denied").ExecuteAsync(context.HttpContext);
            });
        // OIDC handler error logs can contain raw provider callback fields and protocol tokens.
        // The remote failure event emits a fixed diagnostic instead.
        builder.Logging.AddFilter("Microsoft.AspNetCore.Authentication.OpenIdConnect", LogLevel.None);
        ExternalProviders.AddProviders(authentication, builder.Configuration);
        builder.Services.AddAuthorization();
        builder.Services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-XSRF-TOKEN";
            options.Cookie.SecurePolicy = securePolicy;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                }));
            options.OnRejected = (context, _) => new ValueTask(
                Results.Problem(statusCode: 429, title: "Too many authentication attempts").ExecuteAsync(context.HttpContext));
        });
    }

    internal static void UseAccountAuthentication(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (IsPrivateBrowserApi(context))
            {
                context.Response.Headers.CacheControl = "no-store";
                var remote = context.Connection.RemoteIpAddress;
                if (app.Environment.IsDevelopment() && (remote is null || !IPAddress.IsLoopback(remote)))
                {
                    await Results.Problem(statusCode: 404, title: "Unavailable").ExecuteAsync(context);
                    return;
                }
                if (!app.Environment.IsDevelopment() && !context.Request.IsHttps)
                {
                    await Results.Problem(statusCode: 400, title: "HTTPS required").ExecuteAsync(context);
                    return;
                }
            }
            await next();
        });
        // Session verification can fail before the private browser endpoint runs.
        app.UseWhen(IsPrivateBrowserApi, auth =>
            auth.UseExceptionHandler(handler => handler.Run(async context =>
                await Results.Problem(statusCode: 500, title: "Unexpected server error").ExecuteAsync(context))));

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
    }

    private static bool IsPrivateBrowserApi(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api/auth") ||
        (context.Request.Path.StartsWithSegments("/api/trackers") &&
            (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)));
}
