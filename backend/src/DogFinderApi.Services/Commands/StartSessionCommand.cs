using MediatR;

namespace DogFinderApi.Authentication;

public sealed record StartSessionCommand(ApplicationUser User, SessionKey? Current, SessionKey? Previous) : IRequest<StartedSession>;

public sealed class StartSessionCommandHandler(SessionService sessions) : IRequestHandler<StartSessionCommand, StartedSession>
{
    public Task<StartedSession> Handle(StartSessionCommand request, CancellationToken cancellationToken) =>
        sessions.Start(request.User, request.Current, request.Previous, cancellationToken);
}
