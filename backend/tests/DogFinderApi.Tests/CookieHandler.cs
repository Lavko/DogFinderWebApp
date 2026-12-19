using System.Net;

namespace DogFinderApi.Tests;

internal sealed class CookieHandler(CookieContainer cookies) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var cookie = cookies.GetCookieHeader(uri);
        // CookieContainer does not enforce SameSite. Apple's real cross-site POST omits Lax session cookies.
        if (request.Method == HttpMethod.Post && uri.AbsolutePath == "/api/auth/apple/callback")
            cookie = string.Join("; ", cookie.Split("; ").Where(item => !item.StartsWith("DogFinder.Session=")));
        if (cookie.Length > 0) request.Headers.TryAddWithoutValidation("Cookie", cookie);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var headers))
            foreach (var header in headers) cookies.SetCookies(uri, header);
        return response;
    }
}
