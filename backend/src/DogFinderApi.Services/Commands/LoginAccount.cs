using MediatR;

namespace DogFinderApi.Authentication;

public sealed record LoginAccount(Credentials Credentials) : IRequest<ApplicationUser?>;

public sealed class LoginAccountHandler(AccountService accounts) : IRequestHandler<LoginAccount, ApplicationUser?>
{
    public Task<ApplicationUser?> Handle(LoginAccount request, CancellationToken cancellationToken) =>
        accounts.Login(request.Credentials, cancellationToken);
}
