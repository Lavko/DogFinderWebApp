using MediatR;

namespace DogFinderApi.Authentication;

public sealed record RegisterAccount(Credentials Credentials) : IRequest<AccountResult>;

public sealed class RegisterAccountHandler(AccountService accounts) : IRequestHandler<RegisterAccount, AccountResult>
{
    public Task<AccountResult> Handle(RegisterAccount request, CancellationToken cancellationToken) =>
        accounts.Register(request.Credentials, cancellationToken);
}
