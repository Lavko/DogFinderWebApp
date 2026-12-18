using System.ComponentModel.DataAnnotations;
using DogFinderApi.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DogFinderApi.Authentication;

internal sealed record Credentials(string? Email, string? Password)
{
    internal bool Valid() => ValidEmail(Email) && Password is { Length: >= 15 and <= 128 };

    internal static bool ValidEmail(string? value) =>
        value is { Length: > 0 and <= 256 } && value == value.Trim() && new EmailAddressAttribute().IsValid(value);
}

internal enum AccountOutcome { Success, Invalid, Collision }
internal sealed record AccountResult(AccountOutcome Outcome, ApplicationUser? User = null);

internal sealed class AccountService(DogFinderDbContext db, UserManager<ApplicationUser> users)
{
    internal async Task<AccountResult> Register(Credentials input, CancellationToken cancellationToken)
    {
        if (!input.Valid()) return new(AccountOutcome.Invalid);
        var user = NewUser(input.Email!, false);
        return await Create(user, input.Password, null, cancellationToken);
    }

    internal async Task<ApplicationUser?> Login(Credentials input)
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
        if (!await users.CheckPasswordAsync(user, input.Password!))
        {
            await users.AccessFailedAsync(user);
            return null;
        }
        await users.ResetAccessFailedCountAsync(user);
        return user;
    }

    internal async Task<AccountResult> External(string provider, string subject, string? email, bool verified,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(subject) || subject.Length > 255) return new(AccountOutcome.Invalid);
        var existing = await users.FindByLoginAsync(provider, subject);
        if (existing is not null) return new(AccountOutcome.Success, existing);
        if (!verified || !Credentials.ValidEmail(email)) return new(AccountOutcome.Invalid);
        var result = await Create(NewUser(email!, true), null, new UserLoginInfo(provider, subject, provider), cancellationToken);
        if (result.Outcome != AccountOutcome.Collision) return result;
        // A concurrent first login may have committed the same provider identity.
        db.ChangeTracker.Clear();
        existing = await users.FindByLoginAsync(provider, subject);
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
