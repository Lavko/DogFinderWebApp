namespace DogFinderApi.Authentication;

public sealed record StartedSession(Guid SessionId, SessionDto Session);
