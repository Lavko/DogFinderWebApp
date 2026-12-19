using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DogFinderApi.Authentication;

public sealed class AuthSession(ISender sender, TimeProvider clock)
{
    internal const string Scheme = "DogFinder";
    internal const string Cookie = "DogFinder.Session";
    internal const string SessionClaim = "dogfinder_session";
    private const string PreviousUser = "dogfinder_previous_user";
    private const string PreviousSession = "dogfinder_previous_session";

    internal static void CapturePrevious(ClaimsPrincipal principal, AuthenticationProperties properties)
    {
        if (Key(principal) is not { } key) return;
        properties.Items[PreviousUser] = key.UserId.ToString();
        properties.Items[PreviousSession] = key.SessionId.ToString();
    }

    internal async Task<SessionDto> Start(HttpContext context, ApplicationUser user, CancellationToken cancellationToken,
        AuthenticationProperties? providerState = null)
    {
        // Apple's cross-site POST omits the application cookie; verified OIDC state carries the prior session.
        SessionKey? previous = null;
        if (providerState is not null &&
            providerState.Items.TryGetValue(PreviousUser, out var previousUser) &&
            providerState.Items.TryGetValue(PreviousSession, out var previousSession) &&
            Guid.TryParse(previousUser, out var userId) && Guid.TryParse(previousSession, out var sessionId))
            previous = new(userId, sessionId);
        var started = await sender.Send(new StartSessionCommand(user, Key(context.User), previous), cancellationToken);
        var session = started.Session;
        await context.SignInAsync(Scheme, Principal(session.Id, started.SessionId, session.Role), new AuthenticationProperties
        {
            IssuedUtc = clock.GetUtcNow(),
            ExpiresUtc = session.ExpiresAt,
            IsPersistent = false,
            AllowRefresh = false
        });
        return session;
    }

    internal Task<SessionDto?> Resolve(ClaimsPrincipal? principal, CancellationToken cancellationToken) =>
        sender.Send(new ResolveSessionQuery(Key(principal)), cancellationToken);

    internal async Task Validate(CookieValidatePrincipalContext context)
    {
        var key = Key(context.Principal);
        var session = await sender.Send(new ResolveSessionQuery(key), context.HttpContext.RequestAborted);
        if (session is null || key is null)
        {
            context.RejectPrincipal();
            return;
        }
        context.ReplacePrincipal(Principal(session.Id, key.SessionId, session.Role));
    }

    internal async Task End(HttpContext context, CancellationToken cancellationToken)
    {
        await sender.Send(new EndSessionCommand(Key(context.User)), cancellationToken);
        await context.SignOutAsync(Scheme);
    }

    private static SessionKey? Key(ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) &&
        Guid.TryParse(principal?.FindFirstValue(SessionClaim), out var sessionId) ? new(userId, sessionId) : null;

    private static ClaimsPrincipal Principal(Guid userId, Guid sessionId, string role) =>
        new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(SessionClaim, sessionId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], Scheme));
}
