using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Persistence.Repositories;

internal sealed class BudgetRepository(AppDbContext db) : IBudgetRepository
{
    public async Task<IReadOnlyList<Budget>> ListAsync(Guid userId, int? year, int? month, CancellationToken cancellationToken = default)
    {
        IQueryable<Budget> query = db.Budgets.AsNoTracking().Include(b => b.Category).Where(b => b.UserId == userId);
        if (year.HasValue)
        {
            query = query.Where(b => b.Year == year.Value);
        }

        if (month.HasValue)
        {
            query = query.Where(b => b.Month == month.Value);
        }

        return await query
            .OrderByDescending(b => b.Year)
            .ThenByDescending(b => b.Month)
            .ThenBy(b => b.Category!.Name)
            .ToListAsync(cancellationToken);
    }

    public Task<Budget?> GetAsync(Guid userId, Guid budgetId, CancellationToken cancellationToken = default) =>
        db.Budgets.Include(b => b.Category).FirstOrDefaultAsync(b => b.Id == budgetId && b.UserId == userId, cancellationToken);

    public Task<bool> ExistsAsync(Guid userId, Guid categoryId, int year, int month, Guid? excludeId, CancellationToken cancellationToken = default) =>
        db.Budgets.AnyAsync(
            b => b.UserId == userId && b.CategoryId == categoryId && b.Year == year && b.Month == month && (excludeId == null || b.Id != excludeId),
            cancellationToken);

    public void Add(Budget budget) => db.Budgets.Add(budget);

    public void Remove(Budget budget) => db.Budgets.Remove(budget);
}
