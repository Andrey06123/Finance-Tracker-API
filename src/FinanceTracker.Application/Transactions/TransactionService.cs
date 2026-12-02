using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FluentValidation;

namespace FinanceTracker.Application.Transactions;

public interface ITransactionService
{
    Task<PagedResult<TransactionDto>> ListAsync(TransactionQuery query, CancellationToken cancellationToken = default);

    Task<TransactionDto> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<TransactionDto> CreateAsync(CreateTransactionRequest request, CancellationToken cancellationToken = default);

    Task<TransactionDto> UpdateAsync(Guid id, UpdateTransactionRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

/// <summary>
/// Transactions and their effect on account balances. Every change runs in one database transaction:
/// the transaction row and the balance of the affected account(s) are committed together or not at all.
/// </summary>
public sealed class TransactionService(
    ITransactionRepository transactions,
    IAccountRepository accounts,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<CreateTransactionRequest> createValidator,
    IValidator<UpdateTransactionRequest> updateValidator,
    IValidator<TransactionQuery> queryValidator) : ITransactionService
{
    public async Task<PagedResult<TransactionDto>> ListAsync(TransactionQuery query, CancellationToken cancellationToken = default)
    {
        await queryValidator.ValidateAndThrowAsync(query, cancellationToken);
        PagedResult<Transaction> page = await transactions.QueryAsync(currentUser.UserId, query, cancellationToken);
        return page.Map(TransactionDto.From);
    }

    public async Task<TransactionDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        TransactionDto.From(await FindAsync(id, cancellationToken));

    public async Task<TransactionDto> CreateAsync(CreateTransactionRequest request, CancellationToken cancellationToken = default)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);
        (Account account, Category category) = await ResolveReferencesAsync(request.AccountId, request.CategoryId, request.Type, cancellationToken);

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = currentUser.UserId,
            AccountId = account.Id,
            CategoryId = category.Id,
            Amount = request.Amount,
            Type = request.Type,
            Date = request.Date,
            Note = NormalizeNote(request.Note),
        };

        await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                transactions.Add(transaction);
                await unitOfWork.SaveChangesAsync(ct);
                await accounts.AdjustBalanceAsync(account.Id, transaction.BalanceEffect, ct);
            },
            cancellationToken);

        transaction.Account = account;
        transaction.Category = category;
        return TransactionDto.From(transaction);
    }

    public async Task<TransactionDto> UpdateAsync(Guid id, UpdateTransactionRequest request, CancellationToken cancellationToken = default)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);
        Transaction transaction = await FindAsync(id, cancellationToken);
        (Account account, Category category) = await ResolveReferencesAsync(request.AccountId, request.CategoryId, request.Type, cancellationToken);

        Guid oldAccountId = transaction.AccountId;
        decimal oldEffect = transaction.BalanceEffect;

        await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                // Undo the old effect (possibly on another account), then apply the new one.
                await accounts.AdjustBalanceAsync(oldAccountId, -oldEffect, ct);

                transaction.AccountId = account.Id;
                transaction.Account = account;
                transaction.CategoryId = category.Id;
                transaction.Category = category;
                transaction.Amount = request.Amount;
                transaction.Type = request.Type;
                transaction.Date = request.Date;
                transaction.Note = NormalizeNote(request.Note);
                await unitOfWork.SaveChangesAsync(ct);

                await accounts.AdjustBalanceAsync(account.Id, transaction.BalanceEffect, ct);
            },
            cancellationToken);

        return TransactionDto.From(transaction);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Transaction transaction = await FindAsync(id, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                transactions.Remove(transaction);
                await unitOfWork.SaveChangesAsync(ct);
                await accounts.AdjustBalanceAsync(transaction.AccountId, -transaction.BalanceEffect, ct);
            },
            cancellationToken);
    }

    private async Task<(Account Account, Category Category)> ResolveReferencesAsync(
        Guid accountId, Guid categoryId, Domain.Enums.CategoryType type, CancellationToken cancellationToken)
    {
        Guid userId = currentUser.UserId;
        Account? account = await accounts.GetAsync(userId, accountId, cancellationToken);
        if (account is null)
        {
            throw ValidationErrors.For(nameof(CreateTransactionRequest.AccountId), "Account not found.");
        }

        Category? category = await categories.GetAsync(userId, categoryId, cancellationToken);
        if (category is null)
        {
            throw ValidationErrors.For(nameof(CreateTransactionRequest.CategoryId), "Category not found.");
        }

        if (category.Type != type)
        {
            throw ValidationErrors.For(
                nameof(CreateTransactionRequest.Type),
                $"The transaction type must match the category type ({category.Type}).");
        }

        return (account, category);
    }

    private static string? NormalizeNote(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private async Task<Transaction> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await transactions.GetAsync(currentUser.UserId, id, cancellationToken) ?? throw new NotFoundException("Transaction", id);
}
