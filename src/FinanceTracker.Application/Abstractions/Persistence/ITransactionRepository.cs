using FinanceTracker.Application.Common;
using FinanceTracker.Application.Transactions;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Application.Abstractions.Persistence;

/// <summary>Totals of one category in a period.</summary>
public sealed record CategoryTotal(Guid CategoryId, string CategoryName, CategoryType Type, string Color, decimal Total, int Count);

/// <summary>Total of one transaction type in one calendar month.</summary>
public sealed record MonthlyTotal(int Year, int Month, CategoryType Type, decimal Total);

/// <summary>Income/expense totals of a period.</summary>
public sealed record PeriodTotals(decimal Income, decimal Expenses, int Count);

public interface ITransactionRepository
{
    /// <summary>Tracked transaction of the user with account and category loaded, or null.</summary>
    Task<Transaction?> GetAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken = default);

    /// <summary>Filtered, sorted, paginated transactions of the user (account and category loaded).</summary>
    Task<PagedResult<Transaction>> QueryAsync(Guid userId, TransactionQuery query, CancellationToken cancellationToken = default);

    Task<PeriodTotals> GetTotalsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoryTotal>> GetCategoryTotalsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MonthlyTotal>> GetMonthlyTotalsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    void Add(Transaction transaction);

    void Remove(Transaction transaction);
}
