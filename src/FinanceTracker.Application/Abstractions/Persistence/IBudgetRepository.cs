using FinanceTracker.Domain.Entities;

namespace FinanceTracker.Application.Abstractions.Persistence;

public interface IBudgetRepository
{
    /// <summary>Budgets of the user (category included), optionally limited to a year and/or month.</summary>
    Task<IReadOnlyList<Budget>> ListAsync(Guid userId, int? year, int? month, CancellationToken cancellationToken = default);

    /// <summary>Tracked budget of the user (category included), or null.</summary>
    Task<Budget?> GetAsync(Guid userId, Guid budgetId, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid userId, Guid categoryId, int year, int month, Guid? excludeId, CancellationToken cancellationToken = default);

    void Add(Budget budget);

    void Remove(Budget budget);
}
