using Microsoft.AspNetCore.Identity;

namespace DogFinderApi.Authentication;

public sealed class ApplicationUser : IdentityUser<Guid>;

public sealed class ApplicationSession
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}
