using MediatR;

namespace DogFinderApi.Authentication;

public sealed record ExternalAccount(string Provider, string Subject, string? Email, bool Verified) : IRequest<AccountResult>;

public sealed class ExternalAccountHandler(AccountService accounts) : IRequestHandler<ExternalAccount, AccountResult>
{
    public Task<AccountResult> Handle(ExternalAccount request, CancellationToken cancellationToken) =>
        accounts.External(request.Provider, request.Subject, request.Email, request.Verified, cancellationToken);
}
