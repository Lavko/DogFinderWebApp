using DogFinderApi.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Authentication;

public sealed record SessionDto(Guid Id, string Email, bool EmailConfirmed, string Role, DateTime ExpiresAt);
public sealed record SessionKey(Guid UserId, Guid SessionId);
public sealed record StartedSession(Guid SessionId, SessionDto Session);

public sealed class SessionService(DogFinderDbContext db, UserManager<ApplicationUser> users, TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    public async Task<StartedSession> Start(ApplicationUser user, SessionKey? current, SessionKey? previous,
        CancellationToken cancellationToken)
    {
        var roles = await users.GetRolesAsync(user);
        var role = roles.Contains("Admin") ? "Admin" : "User";
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await Remove(current, cancellationToken);
        await Remove(previous, cancellationToken);
        var session = new ApplicationSession
        {
            Id = Guid.NewGuid(), UserId = user.Id, ExpiresAt = clock.GetUtcNow().Add(Lifetime)
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(session.Id, ToDto(user, session, role));
    }

    public async Task<SessionDto?> Resolve(SessionKey? key, CancellationToken cancellationToken)
    {
        if (key is null) return null;
        var now = clock.GetUtcNow();
        var session = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(
            s => s.Id == key.SessionId && s.UserId == key.UserId && s.ExpiresAt > now, cancellationToken);
        if (session is null) return null;
        var user = await users.FindByIdAsync(key.UserId.ToString());
        if (user is null) return null;
        var roles = await users.GetRolesAsync(user);
        return ToDto(user, session, roles.Contains("Admin") ? "Admin" : "User");
    }

    public async Task Remove(SessionKey? key, CancellationToken cancellationToken)
    {
        if (key is not null)
            await db.Sessions.Where(s => s.Id == key.SessionId && s.UserId == key.UserId).ExecuteDeleteAsync(cancellationToken);
    }

    private static SessionDto ToDto(ApplicationUser user, ApplicationSession session, string role) =>
        new(user.Id, user.Email!, user.EmailConfirmed, role, session.ExpiresAt.UtcDateTime);
}
