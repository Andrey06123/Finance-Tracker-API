using FluentValidation;

namespace FinanceTracker.Application.Common;

/// <summary>A calendar month (query string ?year=&amp;month=).</summary>
public sealed class YearMonthQuery
{
    public int Year { get; init; }

    public int Month { get; init; }

    // Methods, not properties: MVC model validation reads every property, even before the values are validated.
    public DateOnly FirstDay() => new(Year, Month, 1);

    public DateOnly LastDay() => FirstDay().AddMonths(1).AddDays(-1);
}

public sealed class YearMonthQueryValidator : AbstractValidator<YearMonthQuery>
{
    public YearMonthQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(Limits.MinYear, Limits.MaxYear);
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
    }
}

/// <summary>An inclusive date range (query string ?from=&amp;to=). Missing ends default to the current month.</summary>
public sealed class DateRangeQuery
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }
}

public sealed class DateRangeQueryValidator : AbstractValidator<DateRangeQuery>
{
    public DateRangeQueryValidator()
    {
        RuleFor(x => x.To)
            .GreaterThanOrEqualTo(x => x.From)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("'to' must not be earlier than 'from'.");
        RuleFor(x => x)
            .Must(x => !x.From.HasValue || !x.To.HasValue || x.To.Value.DayNumber - x.From.Value.DayNumber <= 3660)
            .WithName("To")
            .WithMessage("The range must not be longer than 10 years.");
    }
}
