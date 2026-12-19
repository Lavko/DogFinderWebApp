using FluentValidation;

namespace DogFinderApi.Tracking.GetPositions;

public sealed record HistoryRange(DateTimeOffset From, DateTimeOffset To, int Limit);

public sealed class HistoryRangeValidator : AbstractValidator<HistoryRange>
{
    public const int MaxLimit = 5000;

    public HistoryRangeValidator()
    {
        RuleFor(x => x.To).Must((range, to) => to > range.From && to - range.From <= TimeSpan.FromDays(7));
        RuleFor(x => x.Limit).InclusiveBetween(1, MaxLimit);
    }
}
