using DogFinderApi.Tracking.CreatePosition;
using FluentValidation;

namespace DogFinderApi.Tracking;

public sealed class CreatePositionValidator : AbstractValidator<CreatePositionRequest>
{
    public CreatePositionValidator()
    {
        RuleFor(x => x.Latitude).Must(x => x is >= -90 and <= 90);
        RuleFor(x => x.Longitude).Must(x => x is >= -180 and <= 180);
        RuleFor(x => x.Speed).Must(x => x is null || double.IsFinite(x.Value) && x.Value >= 0);
        RuleFor(x => x.RecordedAt).Must(x => UtcTimestampParser.TryParse(x, out _));
    }
}
