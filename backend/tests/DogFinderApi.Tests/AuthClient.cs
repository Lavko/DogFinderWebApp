using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DogFinderApi.Tests;

internal sealed class AuthClient : IDisposable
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
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    public void Dispose() => Http.Dispose();
}
