using MediatR;

namespace DogFinderApi.Authentication;

public sealed record StartSession(ApplicationUser User, SessionKey? Current, SessionKey? Previous) : IRequest<StartedSession>;

public sealed class StartSessionHandler(SessionService sessions) : IRequestHandler<StartSession, StartedSession>
{
    public Task<StartedSession> Handle(StartSession request, CancellationToken cancellationToken) =>
        sessions.Start(request.User, request.Current, request.Previous, cancellationToken);
}
