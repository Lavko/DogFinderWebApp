using MediatR;

namespace DogFinderApi.Authentication;

public sealed record ResolveSessionQuery(SessionKey? Key) : IRequest<SessionDto?>;

public sealed class ResolveSessionQueryHandler(SessionService sessions) : IRequestHandler<ResolveSessionQuery, SessionDto?>
{
    public Task<SessionDto?> Handle(ResolveSessionQuery request, CancellationToken cancellationToken) =>
        sessions.Resolve(request.Key, cancellationToken);
}
