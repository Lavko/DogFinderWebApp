using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DogFinderApi.Authentication;

public sealed class CredentialRequestFilter(IAntiforgery antiforgery) : IAsyncResourceFilter
{
    private const int MaxCredentialBytes = 4096;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (http.Request.ContentLength > MaxCredentialBytes || !http.Request.HasJsonContentType() ||
            !await antiforgery.IsRequestValidAsync(http))
        {
            context.Result = Invalid();
            return;
        }

        var bodySize = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodySize is { IsReadOnly: false }) bodySize.MaxRequestBodySize = MaxCredentialBytes;
        var executed = await next();
        if (executed.Exception is BadHttpRequestException)
        {
            executed.ExceptionHandled = true;
            executed.Result = Invalid();
        }
    }

    private static ObjectResult Invalid() => new(new ProblemDetails { Status = 400, Title = "Validation failed" })
    {
        StatusCode = 400,
        ContentTypes = { "application/problem+json" }
    };
}
