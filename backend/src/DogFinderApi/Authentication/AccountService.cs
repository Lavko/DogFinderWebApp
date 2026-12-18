using System.ComponentModel.DataAnnotations;
using DogFinderApi.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DogFinderApi.Authentication;

internal sealed record Credentials(string? Email, string? Password)
{
    internal bool Valid() => ValidEmail(Email) && Password is { Length: >= 15 and <= 128 };

    internal static bool ValidEmail(string? value) =>
        value is { Length: > 0 and <= 256 } && value == value.Trim() && new EmailAddressAttribute().IsValid(value);
}

internal enum AccountOutcome { Success, Invalid, Collision }
internal sealed record AccountResult(AccountOutcome Outcome, ApplicationUser? User = null);

internal sealed class AccountService(DogFinderDbContext db, UserManager<ApplicationUser> users,
    IOptions<IdentityOptions> identityOptions, TimeProvider clock)
{
    internal async Task<AccountResult> Register(Credentials input, CancellationToken cancellationToken)
    {
        if (!input.Valid()) return new(AccountOutcome.Invalid);
        var user = NewUser(input.Email!, false);
        return await Create(user, input.Password, null, cancellationToken);
    }

    internal async Task<ApplicationUser?> Login(Credentials input, CancellationToken cancellationToken)
    {
        if (!input.Valid()) return null;
        var user = await users.FindByEmailAsync(input.Email!);
        if (user is null || user.PasswordHash is null)
        {
            // Perform equivalent password hashing for a nonexistent or external-only account.
            _ = users.PasswordHasher.HashPassword(new ApplicationUser(), input.Password!);
            return null;
        }

        if (await users.IsLockedOutAsync(user)) return null;
        var passwordValid = await users.CheckPasswordAsync(user, input.Password!);
        var now = clock.GetUtcNow();
        var unlocked = db.Users.Where(account => account.Id == user.Id &&
            (!account.LockoutEnabled || account.LockoutEnd == null || account.LockoutEnd <= now));
        var stamp = Guid.NewGuid().ToString();
        if (!passwordValid)
        {
            var limit = identityOptions.Value.Lockout.MaxFailedAccessAttempts;
            var lockoutEnd = now.Add(identityOptions.Value.Lockout.DefaultLockoutTimeSpan);
            // Update the counter and lockout together using the current database values.
            await unlocked.Where(account => account.LockoutEnabled).ExecuteUpdateAsync(set => set
                .SetProperty(account => account.AccessFailedCount,
                    account => account.AccessFailedCount + 1 >= limit ? 0 : account.AccessFailedCount + 1)
                .SetProperty(account => account.LockoutEnd,
                    account => account.AccessFailedCount + 1 >= limit ? lockoutEnd : account.LockoutEnd)
                .SetProperty(account => account.ConcurrencyStamp, stamp), cancellationToken);
            return null;
        }

        // A concurrent failed attempt may have locked the account while hashing the password.
        var reset = await unlocked.ExecuteUpdateAsync(set => set
            .SetProperty(account => account.AccessFailedCount, 0)
            .SetProperty(account => account.ConcurrencyStamp, stamp), cancellationToken);
        return reset == 1 ? user : null;
    }

    internal async Task<AccountResult> External(string provider, string subject, string? email, bool verified,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(subject) || subject.Length > 255) return new(AccountOutcome.Invalid);
        // SQL Server pads strings for equality, even with a binary collation.
        // A fixed non-space suffix preserves trailing spaces in the opaque subject.
        var key = subject + "|";
        var existing = await users.FindByLoginAsync(provider, key);
        if (existing is not null) return new(AccountOutcome.Success, existing);
        if (!verified || !Credentials.ValidEmail(email)) return new(AccountOutcome.Invalid);
        var result = await Create(NewUser(email!, true), null, new UserLoginInfo(provider, key, provider), cancellationToken);
        if (result.Outcome != AccountOutcome.Collision) return result;
        // A concurrent first login may have committed the same provider identity.
        db.ChangeTracker.Clear();
        existing = await users.FindByLoginAsync(provider, key);
        return existing is null ? result : new(AccountOutcome.Success, existing);
    }

    private async Task<AccountResult> Create(ApplicationUser user, string? password, UserLoginInfo? login,
        CancellationToken cancellationToken)
    {
        if (await users.FindByEmailAsync(user.Email!) is not null) return new(AccountOutcome.Collision);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var created = password is null ? await users.CreateAsync(user) : await users.CreateAsync(user, password);
            if (!created.Succeeded)
                return new(created.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName")
                    ? AccountOutcome.Collision : AccountOutcome.Invalid);
            if (login is not null && !(await users.AddLoginAsync(user, login)).Succeeded)
                return new(AccountOutcome.Collision);
            if (!(await users.AddToRoleAsync(user, "User")).Succeeded)
                throw new InvalidOperationException("Default account role unavailable.");
            await transaction.CommitAsync(cancellationToken);
            return new(AccountOutcome.Success, user);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return new(AccountOutcome.Collision);
        }
    }

    private static ApplicationUser NewUser(string email, bool confirmed)
    {
        var id = Guid.NewGuid();
        return new ApplicationUser { Id = id, UserName = id.ToString(), Email = email, EmailConfirmed = confirmed };
    }
}
