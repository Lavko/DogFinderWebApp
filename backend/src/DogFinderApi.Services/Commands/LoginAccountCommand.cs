using MediatR;

namespace DogFinderApi.Authentication;

public sealed record LoginAccountCommand(Credentials Credentials) : IRequest<AccountResult>;

public sealed class LoginAccountCommandHandler(AccountService accounts) : IRequestHandler<LoginAccountCommand, AccountResult>
{
    public Task<AccountResult> Handle(LoginAccountCommand request, CancellationToken cancellationToken) =>
        accounts.Login(request.Credentials, cancellationToken);
}
