using MediatR;

namespace DogFinderApi.Authentication;

public sealed record ResolveSession(SessionKey? Key) : IRequest<SessionDto?>;

public sealed class ResolveSessionHandler(SessionService sessions) : IRequestHandler<ResolveSession, SessionDto?>
{
    public Task<SessionDto?> Handle(ResolveSession request, CancellationToken cancellationToken) =>
        sessions.Resolve(request.Key, cancellationToken);
}
