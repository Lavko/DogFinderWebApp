using MediatR;

namespace DogFinderApi.Authentication;

public sealed record EndSession(SessionKey? Key) : IRequest;

public sealed class EndSessionHandler(SessionService sessions) : IRequestHandler<EndSession>
{
    public Task Handle(EndSession request, CancellationToken cancellationToken) =>
        sessions.Remove(request.Key, cancellationToken);
}
