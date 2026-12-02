using FinanceTracker.Application.Common;
using FluentValidation;

namespace FinanceTracker.Application.Budgets;

public sealed class CreateBudgetRequestValidator : AbstractValidator<CreateBudgetRequest>
{
    public CreateBudgetRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
        RuleFor(x => x.Year).InclusiveBetween(Limits.MinYear, Limits.MaxYear);
        RuleFor(x => x.LimitAmount).GreaterThan(0).LessThanOrEqualTo(Limits.MaxAmount).PrecisionScale(18, 2, true);
    }
}

public sealed class UpdateBudgetRequestValidator : AbstractValidator<UpdateBudgetRequest>
{
    public UpdateBudgetRequestValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Month).InclusiveBetween(1, 12);
        RuleFor(x => x.Year).InclusiveBetween(Limits.MinYear, Limits.MaxYear);
        RuleFor(x => x.LimitAmount).GreaterThan(0).LessThanOrEqualTo(Limits.MaxAmount).PrecisionScale(18, 2, true);
    }
}
