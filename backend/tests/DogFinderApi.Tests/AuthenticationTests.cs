using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using DogFinderApi.Authentication;
using DogFinderApi.Tracking;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace DogFinderApi.Tests;

public sealed class AuthenticationTests(TrackingDatabase server) : IClassFixture<TrackingDatabase>, IAsyncLifetime
{
    private const string Password = "synthetic long passphrase";
    private const string Email = "local@example.test";
    private readonly string _database = $"Accounts_{Guid.NewGuid():N}";
    private readonly WebApplicationFactory<Program> _factory = new();
    private readonly FakeProvider _google = new("google", "https://accounts.google.com");
    private readonly FakeProvider _apple = new("apple", "https://appleid.apple.com");

    public async Task InitializeAsync()
    {
        await using var db = server.CreateContext(_database);
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        _google.Dispose();
        _apple.Dispose();
    }

    private AuthClient Client(bool providers = false)
    {
        using var db = server.CreateContext(_database);
        var api = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development").UseSetting("ConnectionStrings:DogFinder", db.Database.GetConnectionString());
            if (!providers) return;
            builder.UseSetting("Authentication:Google:ClientId", _google.ClientId)
                .UseSetting("Authentication:Google:ClientSecret", "synthetic-client-secret")
                .UseSetting("Authentication:Apple:ClientId", _apple.ClientId)
                .UseSetting("Authentication:Apple:TeamId", "synthetic-team")
                .UseSetting("Authentication:Apple:KeyId", "synthetic-key")
                .UseSetting("Authentication:Apple:PrivateKey", _apple.AppleKey.ExportPkcs8PrivateKeyPem())
                .ConfigureTestServices(services =>
                {
                    services.PostConfigure<OpenIdConnectOptions>("google", _google.Configure);
                    services.PostConfigure<OpenIdConnectOptions>("apple", _apple.Configure);
                });
        });
        return new AuthClient(api.Server.CreateHandler(context => context.Connection.RemoteIpAddress = IPAddress.Loopback));
    }

    [Fact]
    public async Task SignupLoginReloadLogoutAndExpiryUseServerOwnedSessions()
    {
        using var client = Client();
        await AssertProblem(await client.Http.GetAsync("/api/auth/session"), 401);
        await AssertProblem(await client.Http.PostAsJsonAsync("/api/auth/register", new { email = Email, password = Password }), 400);
        await AssertProblem(await client.Post("/api/auth/register", new { email = Email, password = "short" }), 400);
        await AssertProblem(await client.Post("/api/auth/register", new { email = Email, password = Password, role = "Admin" }), 400);
        var registered = await client.Post("/api/auth/register", new { email = Email, password = Password });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var identity = await ReadSession(registered);
        Assert.Equal(Email, identity.GetProperty("email").GetString());
        Assert.False(identity.GetProperty("emailConfirmed").GetBoolean());
        Assert.Equal("User", identity.GetProperty("role").GetString());
        var id = identity.GetProperty("id").GetGuid();
        var session = await client.Session();
        Assert.Equal(id, session.GetProperty("id").GetGuid());

        var sessionCookie = client.Cookies.GetCookies(AuthClient.Origin)["DogFinder.Session"]!;
        Assert.True(sessionCookie.HttpOnly);
        Assert.True(sessionCookie.Secure);
        using var replay = Client();
        replay.Cookies.Add(AuthClient.Origin, new Cookie(sessionCookie.Name, sessionCookie.Value, "/") { Secure = true });
        Assert.Equal(id, (await replay.Session()).GetProperty("id").GetGuid());

        await AssertProblem(await client.Http.PostAsync("/api/auth/logout", null), 400);
        Assert.Equal(id, (await client.Session()).GetProperty("id").GetGuid());
        var logout = await client.Post("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        await AssertProblem(await replay.Http.GetAsync("/api/auth/session"), 401);
        await AssertProblem(await client.Http.GetAsync("/api/auth/session"), 401);
        await AssertProblem(await client.Post("/api/auth/login", new { email = Email, password = "incorrect passphrase" }), 401);
        await AssertProblem(await client.Http.GetAsync("/api/auth/session"), 401);
        Assert.Equal(HttpStatusCode.OK, (await client.Post("/api/auth/login", new { email = Email.ToUpperInvariant(), password = Password })).StatusCode);
        Assert.Equal(id, (await client.Session()).GetProperty("id").GetGuid());

        await using var db = server.CreateContext(_database);
        var account = await db.Users.SingleAsync();
        Assert.NotEqual(Password, account.PasswordHash);
        Assert.Equal(id, account.Id);
        await db.Sessions.ExecuteUpdateAsync(set => set.SetProperty(session => session.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
        await AssertProblem(await client.Http.GetAsync("/api/auth/session"), 401);
    }

    [Fact]
    public async Task DuplicateEmailIsRejectedCaseInsensitivelyAndDisabledProviderDoesNotSignIn()
    {
        using var first = Client();
        using var second = Client();
        Assert.Equal(HttpStatusCode.Created, (await first.Post("/api/auth/register", new { email = Email, password = Password })).StatusCode);
        await AssertProblem(await second.Post("/api/auth/register", new { email = Email.ToUpperInvariant(), password = Password }), 409);
        await AssertProblem(await second.Http.GetAsync("/api/auth/session"), 401);
        var redirect = await second.Http.GetAsync("/api/auth/google/start");
        Assert.Equal("/sign-in?error=provider_unavailable", redirect.Headers.Location!.OriginalString);
        await AssertProblem(await second.Http.GetAsync("/api/auth/session"), 401);
        await using var db = server.CreateContext(_database);
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(1, await db.Sessions.CountAsync());
    }

    [Fact]
    public async Task AccountMigrationPreservesTrackingDataOnUpgradeAndRollback()
    {
        await using var db = server.CreateContext(_database);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("CreateTracking");
        var tracker = new Tracker { Id = "TRK-001", OwnerId = "synthetic-owner" };
        db.Trackers.Add(tracker);
        db.Positions.Add(new Position
        {
            TrackerId = tracker.Id, Latitude = 0, Longitude = 0,
            RecordedAt = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero)
        });
        await db.SaveChangesAsync();

        await migrator.MigrateAsync();
        Assert.Empty(await db.Users.ToListAsync());
        Assert.Equal("User", (await db.Roles.SingleAsync()).Name);
        Assert.Equal(tracker.Id, (await db.Positions.SingleAsync()).TrackerId);

        await migrator.MigrateAsync("CreateTracking");
        db.ChangeTracker.Clear();
        Assert.Equal(tracker.Id, (await db.Trackers.SingleAsync()).Id);
        Assert.Equal(tracker.Id, (await db.Positions.SingleAsync()).TrackerId);
    }

    [Theory]
    [InlineData("google")]
    [InlineData("apple")]
    public async Task ProviderSubjectCreatesOneUserAndRepeatCanOmitEmail(string name)
    {
        var provider = name == "google" ? _google : _apple;
        using var browser = Client(true);
        // The relay address is synthetic and is never used for mail.
        var email = name == "apple" ? "dogfinder-synthetic@privaterelay.appleid.com" : Email;
        var first = await provider.SignIn(browser, "provider-subject", email, true);
        Assert.Equal("/account", first);
        var session = await browser.Session();
        Assert.Equal("User", session.GetProperty("role").GetString());
        Assert.True(session.GetProperty("emailConfirmed").GetBoolean());
        var id = session.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.Post("/api/auth/logout", null)).StatusCode);

        using var repeat = Client(true);
        Assert.Equal("/account", await provider.SignIn(repeat, "provider-subject", null, false));
        var repeatSession = await repeat.Session();
        Assert.Equal(id, repeatSession.GetProperty("id").GetGuid());
        Assert.Equal(email, repeatSession.GetProperty("email").GetString());
        await using var db = server.CreateContext(_database);
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(1, await db.UserLogins.CountAsync());
        Assert.Equal(1, await db.Sessions.CountAsync());
    }

    [Theory]
    [InlineData("google")]
    [InlineData("apple")]
    public async Task InvalidProviderCallbacksAndEmailCollisionNeverCreateSession(string name)
    {
        var provider = name == "google" ? _google : _apple;
        using var passwordUser = Client();
        Assert.Equal(HttpStatusCode.Created, (await passwordUser.Post("/api/auth/register", new { email = Email, password = Password })).StatusCode);
        using var browser = Client(true);
        Assert.Equal("/sign-in?error=email_collision", await provider.SignIn(browser, "another-subject", Email, true));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);

        Assert.Contains("/sign-in?error=", await provider.SignIn(browser, "another-subject", "other@example.test", true, error: name == "apple" ? "user_cancelled_authorize" : "access_denied"));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);
        Assert.Contains("/sign-in?error=", await provider.SignIn(browser, "another-subject", "other@example.test", true, tamperState: true));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);
        Assert.Contains("/sign-in?error=", await provider.SignIn(browser, "another-subject", "other@example.test", true, invalidSignature: true));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);
        Assert.Contains("/sign-in?error=", await provider.SignIn(browser, "another-subject", "other@example.test", true, invalidAudience: true));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);
        Assert.Contains("/sign-in?error=", await provider.SignIn(browser, "another-subject", "other@example.test", true, invalidNonce: true));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);
        Assert.Contains("/sign-in?error=", await provider.SignIn(browser, "another-subject", "other@example.test", false));
        await AssertProblem(await browser.Http.GetAsync("/api/auth/session"), 401);
        await using var db = server.CreateContext(_database);
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Empty(await db.UserLogins.ToListAsync());
        Assert.Equal(1, await db.Sessions.CountAsync());
    }

    private static async Task<JsonElement> ReadSession(HttpResponseMessage response)
    {
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private static async Task AssertProblem(HttpResponseMessage response, int status)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(status, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetInt32());
    }

    private sealed class AuthClient : IDisposable
    {
        internal static readonly Uri Origin = new("https://localhost/");
        internal CookieContainer Cookies { get; } = new();
        internal HttpClient Http { get; }

        internal AuthClient(HttpMessageHandler handler)
        {
            Http = new HttpClient(new CookieHandler(Cookies) { InnerHandler = handler }) { BaseAddress = Origin };
        }

        internal async Task<HttpResponseMessage> Post(string path, object? body)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Http.GetAsync("/api/auth/csrf")).StatusCode);
            using var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = body is null ? null : JsonContent.Create(body)
            };
            request.Headers.Add("X-XSRF-TOKEN", Cookies.GetCookies(Origin)["XSRF-TOKEN"]!.Value);
            return await Http.SendAsync(request);
        }

        internal async Task<JsonElement> Session()
        {
            using var response = await Http.GetAsync("/api/auth/session");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await ReadSession(response);
        }

        public void Dispose() => Http.Dispose();
    }

    private sealed class CookieHandler(CookieContainer cookies) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            var cookie = cookies.GetCookieHeader(uri);
            if (cookie.Length > 0) request.Headers.TryAddWithoutValidation("Cookie", cookie);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var headers))
                foreach (var header in headers) cookies.SetCookies(uri, header);
            return response;
        }
    }

    private sealed class FakeProvider(string provider, string issuer) : HttpMessageHandler
    {
        private readonly RSA _rsa = RSA.Create(2048);
        internal ECDsa AppleKey { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        internal string ClientId => $"synthetic-{provider}";
        private string _nonce = "";
        private string _subject = "";
        private string? _email;
        private bool _verified;
        private bool _invalidAudience;
        private bool _invalidNonce;
        private bool _invalidSignature;

        internal void Configure(OpenIdConnectOptions options)
        {
            var configuration = new OpenIdConnectConfiguration
            {
                Issuer = issuer, AuthorizationEndpoint = issuer + "/authorize", TokenEndpoint = issuer + "/token"
            };
            configuration.SigningKeys.Add(new RsaSecurityKey(_rsa) { KeyId = "synthetic-signing-key" });
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            options.Backchannel = new HttpClient(this, disposeHandler: false);
        }

        internal async Task<string> SignIn(AuthClient client, string subject, string? email, bool verified,
            string? error = null, bool tamperState = false, bool invalidAudience = false, bool invalidNonce = false, bool invalidSignature = false)
        {
            _subject = subject;
            _email = email;
            _verified = verified;
            _invalidAudience = invalidAudience;
            _invalidNonce = invalidNonce;
            _invalidSignature = invalidSignature;
            using var start = await client.Http.GetAsync($"/api/auth/{provider}/start");
            Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
            var location = start.Headers.Location!;
            var values = QueryHelpers.ParseQuery(location.Query);
            _nonce = values["nonce"].ToString();
            Assert.NotEmpty(_nonce);
            if (provider == "google") Assert.NotEmpty(values["code_challenge"].ToString());
            var callback = new Dictionary<string, string?>
            {
                ["state"] = tamperState ? "invalid" : values["state"].ToString()
            };
            if (error is null) callback["code"] = "synthetic-code";
            else callback["error"] = error;
            var url = $"/api/auth/{provider}/callback";
            using var response = provider == "apple"
                ? await client.Http.PostAsync(url, new FormUrlEncodedContent(callback))
                : await client.Http.GetAsync(QueryHelpers.AddQueryString(url, callback));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return response.Headers.Location!.OriginalString;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(issuer + "/token", request.RequestUri!.AbsoluteUri);
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal("synthetic-code", form["code"].ToString());
            if (provider == "google") Assert.NotEmpty(form["code_verifier"].ToString());
            else
            {
                var handler = new JwtSecurityTokenHandler();
                handler.ValidateToken(form["client_secret"].ToString(), new TokenValidationParameters
                {
                    ValidIssuer = "synthetic-team",
                    ValidAudience = "https://appleid.apple.com",
                    IssuerSigningKey = new ECDsaSecurityKey(AppleKey)
                    {
                        CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
                    },
                    ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256]
                }, out var validated);
                var secret = Assert.IsType<JwtSecurityToken>(validated);
                Assert.Equal("synthetic-team", secret.Issuer);
                Assert.Equal(ClientId, secret.Subject);
                Assert.Contains("https://appleid.apple.com", secret.Audiences);
                Assert.NotEqual(DateTime.MinValue, secret.IssuedAt);
            }

            var claims = new List<Claim>
            {
                new("sub", _subject),
                new("role", "Admin"), // Provider role claims must never grant local privilege.
                new("nonce", _invalidNonce ? "invalid-nonce" : _nonce),
                new("iat", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
                new("email_verified", _verified ? "true" : "false")
            };
            if (_email is not null) claims.Add(new Claim("email", _email));
            if (provider == "apple") claims.Add(new Claim("is_private_email", "true"));
            using var invalidKey = _invalidSignature ? RSA.Create(2048) : null;
            var signingKey = new RsaSecurityKey(invalidKey ?? _rsa)
            {
                KeyId = "synthetic-signing-key",
                CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
            };
            var token = new JwtSecurityToken(issuer, _invalidAudience ? "wrong-client" : ClientId, claims,
                DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
                new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    access_token = "synthetic-access-token", token_type = "Bearer", expires_in = 300,
                    id_token = new JwtSecurityTokenHandler().WriteToken(token)
                })
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _rsa.Dispose(); AppleKey.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
