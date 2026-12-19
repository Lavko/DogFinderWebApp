using MediatR;

namespace DogFinderApi.Authentication;

public sealed record RegisterAccountCommand(Credentials Credentials) : IRequest<AccountResult>;

public sealed class RegisterAccountCommandHandler(AccountService accounts) : IRequestHandler<RegisterAccountCommand, AccountResult>
{
    public Task<AccountResult> Handle(RegisterAccountCommand request, CancellationToken cancellationToken) =>
        accounts.Register(request.Credentials, cancellationToken);
}
