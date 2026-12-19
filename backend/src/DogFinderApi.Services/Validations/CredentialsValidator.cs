using System.ComponentModel.DataAnnotations;
using FluentValidation;

namespace DogFinderApi.Authentication.Validations;

public sealed class CredentialsValidator : AbstractValidator<Credentials>
{
    public CredentialsValidator()
    {
        RuleFor(x => x.Email).Must(ValidEmail);
        RuleFor(x => x.Password).Must(x => x is { Length: >= 15 and <= 128 });
    }

    public static bool ValidEmail(string? value) =>
        value is { Length: > 0 and <= 256 } && value == value.Trim() && new EmailAddressAttribute().IsValid(value);
}
