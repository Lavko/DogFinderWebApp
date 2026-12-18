using System.Security.Claims;
using DogFinderApi.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Authentication;

internal sealed record SessionDto(Guid Id, string Email, bool EmailConfirmed, string Role, DateTime ExpiresAt);

internal sealed class AuthSession(DogFinderDbContext db, UserManager<ApplicationUser> users, TimeProvider clock)
{
    internal const string Scheme = "DogFinder";
    internal const string Cookie = "DogFinder.Session";
    internal const string SessionClaim = "dogfinder_session";
    private const string PreviousUser = "dogfinder_previous_user";
    private const string PreviousSession = "dogfinder_previous_session";
    internal static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    internal static void CapturePrevious(ClaimsPrincipal principal, AuthenticationProperties properties)
    {
        if (!TryIds(principal, out var userId, out var sessionId)) return;
        properties.Items[PreviousUser] = userId.ToString();
        properties.Items[PreviousSession] = sessionId.ToString();
    }

    internal async Task<SessionDto> Start(HttpContext context, ApplicationUser user, CancellationToken cancellationToken,
        AuthenticationProperties? providerState = null)
    {
        var roles = await users.GetRolesAsync(user);
        var role = roles.Contains("Admin") ? "Admin" : "User";
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await Remove(context.User, cancellationToken);
        // The application cookie is absent on Apple's cross-site POST. The verified OIDC
        // state carries the prior session from the same-origin start request.
        if (providerState is not null &&
            providerState.Items.TryGetValue(PreviousUser, out var previousUser) &&
            providerState.Items.TryGetValue(PreviousSession, out var previousSession) &&
            Guid.TryParse(previousUser, out var previousUserId) &&
            Guid.TryParse(previousSession, out var previousSessionId))
            await Remove(previousUserId, previousSessionId, cancellationToken);
        var session = new ApplicationSession
        {
            Id = Guid.NewGuid(), UserId = user.Id, ExpiresAt = clock.GetUtcNow().Add(Lifetime)
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await context.SignInAsync(Scheme, Principal(user, session.Id, role), new AuthenticationProperties
        {
            IssuedUtc = clock.GetUtcNow(),
            ExpiresUtc = session.ExpiresAt,
            IsPersistent = false,
            AllowRefresh = false
        });
        return ToDto(user, session, role);
    }

    internal async Task<SessionDto?> Resolve(ClaimsPrincipal? principal, CancellationToken cancellationToken)
    {
        if (!TryIds(principal, out var userId, out var sessionId)) return null;
        var now = clock.GetUtcNow();
        var session = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(
            s => s.Id == sessionId && s.UserId == userId && s.ExpiresAt > now, cancellationToken);
        if (session is null) return null;
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return null;
        var roles = await users.GetRolesAsync(user);
        return ToDto(user, session, roles.Contains("Admin") ? "Admin" : "User");
    }

    internal async Task Validate(CookieValidatePrincipalContext context)
    {
        var session = await Resolve(context.Principal, context.HttpContext.RequestAborted);
        if (session is null)
        {
            context.RejectPrincipal();
            return;
        }
        var sessionId = Guid.Parse(context.Principal!.FindFirstValue(SessionClaim)!);
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.Id.ToString()),
            new Claim(SessionClaim, sessionId.ToString()),
            new Claim(ClaimTypes.Role, session.Role)
        ], Scheme);
        context.ReplacePrincipal(new ClaimsPrincipal(identity));
    }

    internal async Task End(HttpContext context, CancellationToken cancellationToken)
    {
        await Remove(context.User, cancellationToken);
        await context.SignOutAsync(Scheme);
    }

    private async Task Remove(ClaimsPrincipal? principal, CancellationToken cancellationToken)
    {
        if (TryIds(principal, out var userId, out var sessionId))
            await Remove(userId, sessionId, cancellationToken);
    }

    private Task<int> Remove(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        return db.Sessions.Where(s => s.Id == sessionId && s.UserId == userId).ExecuteDeleteAsync(cancellationToken);
    }

    private static bool TryIds(ClaimsPrincipal? principal, out Guid userId, out Guid sessionId)
    {
        sessionId = default;
        return Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out userId)
            && Guid.TryParse(principal?.FindFirstValue(SessionClaim), out sessionId);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user, Guid sessionId, string role) =>
        new(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(SessionClaim, sessionId.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], Scheme));

    private static SessionDto ToDto(ApplicationUser user, ApplicationSession session, string role) =>
        new(user.Id, user.Email!, user.EmailConfirmed, role, session.ExpiresAt.UtcDateTime);
}
