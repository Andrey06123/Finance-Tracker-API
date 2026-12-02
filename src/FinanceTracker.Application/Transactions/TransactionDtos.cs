using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Application.Transactions;

public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    Guid CategoryId,
    string CategoryName,
    decimal Amount,
    CategoryType Type,
    DateOnly Date,
    string? Note)
{
    public static TransactionDto From(Transaction t) =>
        new(t.Id, t.AccountId, t.Account?.Name ?? string.Empty, t.CategoryId, t.Category?.Name ?? string.Empty, t.Amount, t.Type, t.Date, t.Note);
}

/// <param name="Amount">Positive amount; <paramref name="Type"/> decides the direction.</param>
/// <param name="Type">Must equal the type of the category.</param>
public sealed record CreateTransactionRequest(Guid AccountId, Guid CategoryId, decimal Amount, CategoryType Type, DateOnly Date, string? Note);

public sealed record UpdateTransactionRequest(Guid AccountId, Guid CategoryId, decimal Amount, CategoryType Type, DateOnly Date, string? Note);

public enum TransactionSortBy
{
    Date = 0,
    Amount = 1,
}

public enum SortDirection
{
    Desc = 0,
    Asc = 1,
}

/// <summary>Filtering, sorting and pagination of GET /api/transactions.</summary>
public sealed class TransactionQuery
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public Guid? CategoryId { get; init; }

    public Guid? AccountId { get; init; }

    public CategoryType? Type { get; init; }

    public TransactionSortBy SortBy { get; init; } = TransactionSortBy.Date;

    public SortDirection SortDirection { get; init; } = SortDirection.Desc;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
