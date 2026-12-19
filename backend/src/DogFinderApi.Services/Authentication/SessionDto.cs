namespace DogFinderApi.Authentication;

public sealed record SessionDto(Guid Id, string Email, bool EmailConfirmed, string Role, DateTime ExpiresAt);
