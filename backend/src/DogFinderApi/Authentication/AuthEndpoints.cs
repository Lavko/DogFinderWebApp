using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;

namespace DogFinderApi.Authentication;

internal static class AuthEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapGet("/csrf", CsrfToken).WithName("getCsrfToken");
        group.MapPost("/register", Register).WithName("register").RequireRateLimiting("auth");
        group.MapPost("/login", Login).WithName("login").RequireRateLimiting("auth");
        group.MapGet("/session", Session).WithName("getSession").RequireAuthorization();
        group.MapPost("/logout", Logout).WithName("logout").RequireAuthorization();
        group.MapGet("/{provider}/start", StartProvider).WithName("startProvider").RequireRateLimiting("auth");
        // Enabled callbacks are intercepted and validated by the OIDC handler.
        group.MapGet("/google/callback", () => Results.Problem(statusCode: 404, title: "Provider unavailable"));
        group.MapPost("/apple/callback", () => Results.Problem(statusCode: 404, title: "Provider unavailable"));
    }

    private static IResult CsrfToken(HttpContext context, IAntiforgery antiforgery)
    {
        var token = antiforgery.GetAndStoreTokens(context);
        context.Response.Cookies.Append("XSRF-TOKEN", token.RequestToken!, new CookieOptions
        {
            HttpOnly = false, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/",
            IsEssential = true
        });
        return Results.NoContent();
    }

    private static async Task<IResult> Register(HttpContext context, IAntiforgery antiforgery,
        AccountService accounts, AuthSession sessions, CancellationToken cancellationToken)
    {
        var input = await ReadInput(context, antiforgery, cancellationToken);
        if (input is null) return Invalid();

        var result = await accounts.Register(input, cancellationToken);
        if (result.Outcome == AccountOutcome.Collision)
            return Results.Problem(statusCode: 409, title: "Account already exists");
        if (result.Outcome == AccountOutcome.Invalid) return Invalid();

        var session = await sessions.Start(context, result.User!, cancellationToken);
        return Results.Json(session, statusCode: 201);
    }

    private static async Task<IResult> Login(HttpContext context, IAntiforgery antiforgery,
        AccountService accounts, AuthSession sessions, CancellationToken cancellationToken)
    {
        var input = await ReadInput(context, antiforgery, cancellationToken);
        if (input is null) return Invalid();
        var user = await accounts.Login(input, cancellationToken);
        return user is null ? Results.Problem(statusCode: 401, title: "Invalid credentials")
            : Results.Ok(await sessions.Start(context, user, cancellationToken));
    }

    private static async Task<IResult> Session(HttpContext context, AuthSession sessions, CancellationToken cancellationToken)
    {
        var session = await sessions.Resolve(context.User, cancellationToken);
        return session is null ? Results.Problem(statusCode: 401, title: "Session unavailable")
            : Results.Ok(session);
    }

    private static async Task<IResult> Logout(HttpContext context, IAntiforgery antiforgery,
        AuthSession sessions, CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(context)) return Invalid();
        await sessions.End(context, cancellationToken);
        context.Response.Cookies.Delete("XSRF-TOKEN", new CookieOptions { Path = "/" });
        return Results.NoContent();
    }

    private static async Task<IResult> StartProvider(string provider, HttpContext context, IAuthenticationSchemeProvider schemes)
    {
        if (provider is not (ExternalProviders.Google or ExternalProviders.Apple))
            return Results.Problem(statusCode: 404, title: "Provider unavailable");
        if (await schemes.GetSchemeAsync(provider) is null)
            return Results.Redirect("/sign-in?error=provider_unavailable");
        var properties = new AuthenticationProperties { RedirectUri = "/account" };
        AuthSession.CapturePrevious(context.User, properties);
        return Results.Challenge(properties, [provider]);
    }

    private static async Task<Credentials?> ReadInput(HttpContext context, IAntiforgery antiforgery,
        CancellationToken cancellationToken)
    {
        const int maxCredentialBytes = 4096;
        if (context.Request.ContentLength > maxCredentialBytes || !context.Request.HasJsonContentType()
            || !await antiforgery.IsRequestValidAsync(context)) return null;
        var bodySize = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (bodySize is { IsReadOnly: false }) bodySize.MaxRequestBodySize = maxCredentialBytes;
        try
        {
            var input = await JsonSerializer.DeserializeAsync<Credentials>(context.Request.Body, JsonOptions, cancellationToken);
            return input?.Valid() == true ? input : null;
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
}
