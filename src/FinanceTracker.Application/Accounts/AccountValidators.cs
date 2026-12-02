using FluentValidation;

namespace FinanceTracker.Application.Accounts;

public sealed class CreateAccountRequestValidator : AbstractValidator<CreateAccountRequest>
{
    public CreateAccountRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Z]{3}$").WithMessage("Currency must be a 3-letter ISO 4217 code, e.g. EUR.");
        RuleFor(x => x.InitialBalance).InclusiveBetween(-1_000_000_000_000m, 1_000_000_000_000m).PrecisionScale(18, 2, true);
    }
}

public sealed class UpdateAccountRequestValidator : AbstractValidator<UpdateAccountRequest>
{
    public UpdateAccountRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Currency).NotEmpty().Matches("^[A-Z]{3}$").WithMessage("Currency must be a 3-letter ISO 4217 code, e.g. EUR.");
    }
}
