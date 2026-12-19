using MediatR;

namespace DogFinderApi.Authentication;

public sealed record EndSessionCommand(SessionKey? Key) : IRequest;

public sealed class EndSessionCommandHandler(SessionService sessions) : IRequestHandler<EndSessionCommand>
{
    public Task Handle(EndSessionCommand request, CancellationToken cancellationToken) =>
        sessions.Remove(request.Key, cancellationToken);
}
