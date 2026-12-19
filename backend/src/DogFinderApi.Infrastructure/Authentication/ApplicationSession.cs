namespace DogFinderApi.Authentication;

public sealed class ApplicationSession
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}
