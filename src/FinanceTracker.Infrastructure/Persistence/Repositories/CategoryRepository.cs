using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Persistence.Repositories;

internal sealed class CategoryRepository(AppDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> ListAsync(Guid userId, CategoryType? type, CancellationToken cancellationToken = default)
    {
        IQueryable<Category> query = db.Categories.AsNoTracking().Where(c => c.UserId == userId);
        if (type.HasValue)
        {
            query = query.Where(c => c.Type == type.Value);
        }

        return await query.OrderBy(c => c.Type).ThenBy(c => c.Name).ToListAsync(cancellationToken);
    }

    public Task<Category?> GetAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default) =>
        db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId, cancellationToken);

    public Task<bool> NameExistsAsync(Guid userId, string name, CategoryType type, Guid? excludeId, CancellationToken cancellationToken = default)
    {
        string lowered = name.ToLower();
        return db.Categories.AnyAsync(
            c => c.UserId == userId && c.Type == type && c.Name.ToLower() == lowered && (excludeId == null || c.Id != excludeId),
            cancellationToken);
    }

    public async Task<bool> IsInUseAsync(Guid categoryId, CancellationToken cancellationToken = default) =>
        await db.Transactions.AnyAsync(t => t.CategoryId == categoryId, cancellationToken)
        || await db.Budgets.AnyAsync(b => b.CategoryId == categoryId, cancellationToken);

    public void Add(Category category) => db.Categories.Add(category);

    public void Remove(Category category) => db.Categories.Remove(category);
}
