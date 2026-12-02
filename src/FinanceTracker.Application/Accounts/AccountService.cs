using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FluentValidation;

namespace FinanceTracker.Application.Accounts;

public interface IAccountService
{
    Task<IReadOnlyList<AccountDto>> ListAsync(CancellationToken cancellationToken = default);

    Task<AccountDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AccountDto> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken = default);

    Task<AccountDto> UpdateAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class AccountService(
    IAccountRepository accounts,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<CreateAccountRequest> createValidator,
    IValidator<UpdateAccountRequest> updateValidator) : IAccountService
{
    public async Task<IReadOnlyList<AccountDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Account> list = await accounts.ListAsync(currentUser.UserId, cancellationToken);
        return list.Select(AccountDto.From).ToList();
    }

    public async Task<AccountDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        AccountDto.From(await FindAsync(id, cancellationToken));

    public async Task<AccountDto> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken = default)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        var account = new Account
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.UserId,
            Name = request.Name.Trim(),
            Type = request.Type,
            Currency = request.Currency,
            Balance = request.InitialBalance,
        };

        accounts.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AccountDto.From(account);
    }

    public async Task<AccountDto> UpdateAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        Account account = await FindAsync(id, cancellationToken);
        account.Name = request.Name.Trim();
        account.Type = request.Type;
        account.Currency = request.Currency;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return AccountDto.From(account);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Account account = await FindAsync(id, cancellationToken);
        if (await accounts.HasTransactionsAsync(account.Id, cancellationToken))
        {
            throw new ConflictException("The account has transactions. Delete or move them first.");
        }

        accounts.Remove(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Account> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await accounts.GetAsync(currentUser.UserId, id, cancellationToken) ?? throw new NotFoundException("Account", id);
}
