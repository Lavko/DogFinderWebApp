using System.IdentityModel.Tokens.Jwt;
using MediatR;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace DogFinderApi.Authentication;

internal static class ExternalProviders
{
    internal const string Google = "google";
    internal const string Apple = "apple";

    internal static void AddProviders(AuthenticationBuilder authentication, IConfiguration configuration)
    {
        var google = configuration.GetSection("Authentication:Google");
        if (Configured(google, "ClientId", "ClientSecret"))
        {
            authentication.AddOpenIdConnect(Google, options =>
            {
                Configure(options, Google, "https://accounts.google.com", google["ClientId"]!);
                options.ClientSecret = google["ClientSecret"];
                options.UsePkce = true;
                options.ResponseMode = OpenIdConnectResponseMode.Query;
                options.TokenValidationParameters.ValidIssuers = ["https://accounts.google.com", "accounts.google.com"];
            });
        }

        var apple = configuration.GetSection("Authentication:Apple");
        if (Configured(apple, "ClientId", "TeamId", "KeyId", "PrivateKey"))
        {
            authentication.AddOpenIdConnect(Apple, options =>
            {
                Configure(options, Apple, "https://appleid.apple.com", apple["ClientId"]!);
                options.UsePkce = false;
                options.ResponseMode = OpenIdConnectResponseMode.FormPost;
                options.Events.OnAuthorizationCodeReceived = context =>
                {
                    context.TokenEndpointRequest!.ClientSecret = AppleSecret(apple,
                        context.HttpContext.RequestServices.GetRequiredService<TimeProvider>());
                    return Task.CompletedTask;
                };
            });
        }
    }

    private static bool Configured(IConfiguration section, params string[] keys) =>
        keys.All(key => !string.IsNullOrWhiteSpace(section[key]));

    private static void Configure(OpenIdConnectOptions options, string provider, string authority, string clientId)
    {
        options.Authority = authority;
        options.ClientId = clientId;
        options.SignInScheme = AuthSession.Scheme;
        options.CallbackPath = $"/api/auth/{provider}/callback";
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Disable;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("email");
        options.MapInboundClaims = false;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.SaveTokens = false;
        options.RequireHttpsMetadata = true;
        options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
        options.TokenValidationParameters.ValidateIssuerSigningKey = true;
        options.RemoteAuthenticationTimeout = TimeSpan.FromMinutes(10);
        options.Events.OnRemoteFailure = context =>
        {
            context.HandleResponse();
            context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("DogFinderApi.Authentication.ExternalProviders")
                .LogWarning("External sign-in failed for {Provider}.", provider);
            context.Response.Redirect("/sign-in?error=provider_failed");
            return Task.CompletedTask;
        };
        options.Events.OnAccessDenied = context =>
        {
            context.HandleResponse();
            context.Response.Redirect("/sign-in?error=provider_cancelled");
            return Task.CompletedTask;
        };
        options.Events.OnTicketReceived = async context =>
        {
            context.HandleResponse();
            var http = context.HttpContext;
            var subject = context.Principal?.FindFirst("sub")?.Value;
            var email = context.Principal?.FindFirst("email")?.Value;
            var verified = string.Equals(context.Principal?.FindFirst("email_verified")?.Value,
                "true", StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(subject))
            {
                context.Response.Redirect("/sign-in?error=provider_failed");
                return;
            }

            try
            {
                var sender = http.RequestServices.GetRequiredService<ISender>();
                var result = await sender.Send(new ExternalAccountCommand(provider, subject, email, verified), http.RequestAborted);
                if (result.Outcome == AccountOutcome.Success)
                {
                    var existing = await http.AuthenticateAsync(AuthSession.Scheme);
                    if (existing.Succeeded) http.User = existing.Principal!;
                    await http.RequestServices.GetRequiredService<AuthSession>()
                        .Start(http, result.User!, http.RequestAborted, context.Properties);
                    context.Response.Redirect("/account");
                }
                else
                {
                    context.Response.Redirect(result.Outcome == AccountOutcome.Collision
                        ? "/sign-in?error=email_collision" : "/sign-in?error=provider_failed");
                }
            }
            catch (Exception) when (!http.RequestAborted.IsCancellationRequested)
            {
                context.Response.Redirect("/sign-in?error=provider_failed");
            }
        };
    }

    private static string AppleSecret(IConfiguration apple, TimeProvider clock)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(apple["PrivateKey"]!);
        var signingKey = new ECDsaSecurityKey(key)
        {
            KeyId = apple["KeyId"],
            CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
        };
        var now = clock.GetUtcNow();
        var token = new JwtSecurityToken(
            issuer: apple["TeamId"], audience: "https://appleid.apple.com",
            claims:
            [
                new System.Security.Claims.Claim("sub", apple["ClientId"]!),
                new System.Security.Claims.Claim("iat", now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
                    System.Security.Claims.ClaimValueTypes.Integer64)
            ],
            notBefore: now.UtcDateTime, expires: now.AddMinutes(5).UtcDateTime,
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.EcdsaSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
