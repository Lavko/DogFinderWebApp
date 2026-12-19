using System.Text.Json;
using DogFinderApi.Authentication.Validations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MediatR;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;

namespace DogFinderApi.Authentication;

[Route("api/auth")]
public sealed class AuthController(IAntiforgery antiforgery, ISender sender, AuthSession sessions, IAuthenticationSchemeProvider schemes, CredentialsValidator validator) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    [HttpGet("google/callback")]
    [HttpPost("apple/callback")]
    public IResult UnavailableProvider() => Results.Problem(statusCode: 404, title: "Provider unavailable");

    [HttpGet("csrf", Name = "getCsrfToken")]
    public IResult CsrfToken()
    {
        var token = antiforgery.GetAndStoreTokens(HttpContext);
        HttpContext.Response.Cookies.Append("XSRF-TOKEN", token.RequestToken!, new CookieOptions
        {
            HttpOnly = false, Secure = HttpContext.Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/",
            IsEssential = true
        });
        return Results.NoContent();
    }

    [HttpPost("register", Name = "register")]
    [EnableRateLimiting("auth")]
    public async Task<IResult> Register(CancellationToken cancellationToken)
    {
        var input = await ReadInput(cancellationToken);
        if (input is null) return Invalid();

        var result = await sender.Send(new RegisterAccount(input), cancellationToken);
        if (result.Outcome == AccountOutcome.Collision)
            return Results.Problem(statusCode: 409, title: "Account already exists");
        if (result.Outcome == AccountOutcome.Invalid) return Invalid();

        var session = await sessions.Start(HttpContext, result.User!, cancellationToken);
        return Results.Json(session, statusCode: 201);
    }

    [HttpPost("login", Name = "login")]
    [EnableRateLimiting("auth")]
    public async Task<IResult> Login(CancellationToken cancellationToken)
    {
        var input = await ReadInput(cancellationToken);
        if (input is null) return Invalid();
        var user = await sender.Send(new LoginAccount(input), cancellationToken);
        return user is null ? Results.Problem(statusCode: 401, title: "Invalid credentials")
            : Results.Ok(await sessions.Start(HttpContext, user, cancellationToken));
    }

    [HttpGet("session", Name = "getSession")]
    [Authorize]
    public async Task<IResult> Session(CancellationToken cancellationToken)
    {
        var session = await sessions.Resolve(User, cancellationToken);
        return session is null ? Results.Problem(statusCode: 401, title: "Session unavailable")
            : Results.Ok(session);
    }

    [HttpPost("logout", Name = "logout")]
    [Authorize]
    public async Task<IResult> Logout(CancellationToken cancellationToken)
    {
        if (!await antiforgery.IsRequestValidAsync(HttpContext)) return Invalid();
        await sessions.End(HttpContext, cancellationToken);
        HttpContext.Response.Cookies.Delete("XSRF-TOKEN", new CookieOptions { Path = "/" });
        return Results.NoContent();
    }

    [HttpGet("{provider}/start", Name = "startProvider")]
    [EnableRateLimiting("auth")]
    public async Task<IResult> StartProvider(string provider)
    {
        if (provider is not (ExternalProviders.Google or ExternalProviders.Apple))
            return Results.Problem(statusCode: 404, title: "Provider unavailable");
        if (await schemes.GetSchemeAsync(provider) is null)
            return Results.Redirect("/sign-in?error=provider_unavailable");
        var properties = new AuthenticationProperties { RedirectUri = "/account" };
        AuthSession.CapturePrevious(HttpContext.User, properties);
        return Results.Challenge(properties, [provider]);
    }

    private async Task<Credentials?> ReadInput(CancellationToken cancellationToken)
    {
        const int maxCredentialBytes = 4096;
        if (HttpContext.Request.ContentLength > maxCredentialBytes || !HttpContext.Request.HasJsonContentType()
            || !await antiforgery.IsRequestValidAsync(HttpContext)) return null;
        var bodySize = HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (bodySize is { IsReadOnly: false }) bodySize.MaxRequestBodySize = maxCredentialBytes;
        try
        {
            var input = await JsonSerializer.DeserializeAsync<Credentials>(HttpContext.Request.Body, JsonOptions, cancellationToken);
            return input is not null && validator.Validate(input).IsValid ? input : null;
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
