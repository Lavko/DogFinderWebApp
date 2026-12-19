using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace DogFinderApi.Tests;

internal sealed class FakeProvider(string provider, string issuer) : HttpMessageHandler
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
        string? error = null, bool tamperState = false, bool invalidAudience = false, bool invalidNonce = false, bool invalidSignature = false,
        string? errorDescription = null, string? errorUri = null)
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
        else
        {
            callback["error"] = error;
            if (errorDescription is not null) callback["error_description"] = errorDescription;
            if (errorUri is not null) callback["error_uri"] = errorUri;
        }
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
