using MediatR;

namespace DogFinderApi.Authentication;

public sealed record ExternalAccountCommand(string Provider, string Subject, string? Email, bool Verified) : IRequest<AccountResult>;

public sealed class ExternalAccountCommandHandler(AccountService accounts) : IRequestHandler<ExternalAccountCommand, AccountResult>
{
    public Task<AccountResult> Handle(ExternalAccountCommand request, CancellationToken cancellationToken) =>
        accounts.External(request.Provider, request.Subject, request.Email, request.Verified, cancellationToken);
}
