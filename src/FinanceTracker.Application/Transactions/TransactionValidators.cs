using FinanceTracker.Application.Common;
using FluentValidation;

namespace FinanceTracker.Application.Transactions;

public sealed class CreateTransactionRequestValidator : AbstractValidator<CreateTransactionRequest>
{
    public CreateTransactionRequestValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(Limits.MaxAmount).PrecisionScale(18, 2, true);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Date).InclusiveBetween(new DateOnly(Limits.MinYear, 1, 1), new DateOnly(Limits.MaxYear, 12, 31));
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class UpdateTransactionRequestValidator : AbstractValidator<UpdateTransactionRequest>
{
    public UpdateTransactionRequestValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.CategoryId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(Limits.MaxAmount).PrecisionScale(18, 2, true);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Date).InclusiveBetween(new DateOnly(Limits.MinYear, 1, 1), new DateOnly(Limits.MaxYear, 12, 31));
        RuleFor(x => x.Note).MaximumLength(500);
    }
}

public sealed class TransactionQueryValidator : AbstractValidator<TransactionQuery>
{
    public TransactionQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Limits.MaxPageSize);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.SortBy).IsInEnum();
        RuleFor(x => x.SortDirection).IsInEnum();
        RuleFor(x => x.To)
            .GreaterThanOrEqualTo(x => x.From)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("'to' must not be earlier than 'from'.");
    }
}
