using FluentValidation;

namespace DogFinderApi.Tracking;

public sealed class TrackerIdValidator : AbstractValidator<string>
{
    public TrackerIdValidator()
    {
        RuleFor(id => id).Must(id => id.Length is >= 1 and <= 100 &&
            id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
    }
}
