using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Application.Abstractions.Persistence;

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> ListAsync(Guid userId, CategoryType? type, CancellationToken cancellationToken = default);

    /// <summary>Tracked category of the user, or null.</summary>
    Task<Category?> GetAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default);

    Task<bool> NameExistsAsync(Guid userId, string name, CategoryType type, Guid? excludeId, CancellationToken cancellationToken = default);

    /// <summary>True when transactions or budgets reference the category.</summary>
    Task<bool> IsInUseAsync(Guid categoryId, CancellationToken cancellationToken = default);

    void Add(Category category);

    void Remove(Category category);
}
