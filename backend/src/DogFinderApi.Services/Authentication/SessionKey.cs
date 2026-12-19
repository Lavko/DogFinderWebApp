namespace DogFinderApi.Authentication;

public sealed record SessionKey(Guid UserId, Guid SessionId);
