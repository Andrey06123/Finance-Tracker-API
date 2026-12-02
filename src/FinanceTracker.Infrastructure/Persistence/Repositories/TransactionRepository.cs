using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Application.Transactions;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Persistence.Repositories;

internal sealed class TransactionRepository(AppDbContext db) : ITransactionRepository
{
    public Task<Transaction?> GetAsync(Guid userId, Guid transactionId, CancellationToken cancellationToken = default) =>
        db.Transactions
            .Include(t => t.Account)
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == transactionId && t.UserId == userId, cancellationToken);

    public async Task<PagedResult<Transaction>> QueryAsync(Guid userId, TransactionQuery query, CancellationToken cancellationToken = default)
    {
        IQueryable<Transaction> filtered = db.Transactions.AsNoTracking().Where(t => t.UserId == userId);
        if (query.From.HasValue)
        {
            filtered = filtered.Where(t => t.Date >= query.From.Value);
        }

        if (query.To.HasValue)
        {
            filtered = filtered.Where(t => t.Date <= query.To.Value);
        }

        if (query.CategoryId.HasValue)
        {
            filtered = filtered.Where(t => t.CategoryId == query.CategoryId.Value);
        }

        if (query.AccountId.HasValue)
        {
            filtered = filtered.Where(t => t.AccountId == query.AccountId.Value);
        }

        if (query.Type.HasValue)
        {
            filtered = filtered.Where(t => t.Type == query.Type.Value);
        }

        int total = await filtered.CountAsync(cancellationToken);

        bool ascending = query.SortDirection == SortDirection.Asc;
        IOrderedQueryable<Transaction> sorted = query.SortBy switch
        {
            TransactionSortBy.Amount => ascending
                ? filtered.OrderBy(t => t.Amount).ThenBy(t => t.Date)
                : filtered.OrderByDescending(t => t.Amount).ThenByDescending(t => t.Date),
            _ => ascending
                ? filtered.OrderBy(t => t.Date).ThenBy(t => t.Amount)
                : filtered.OrderByDescending(t => t.Date).ThenByDescending(t => t.Amount),
        };

        // The id makes the order deterministic, so pages never overlap.
        List<Transaction> items = await sorted
            .ThenBy(t => t.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Include(t => t.Account)
            .Include(t => t.Category)
            .ToListAsync(cancellationToken);

        return new PagedResult<Transaction>(items, query.Page, query.PageSize, total);
    }

    public async Task<PeriodTotals> GetTotalsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var rows = await InPeriod(userId, from, to)
            .GroupBy(t => t.Type)
            .Select(g => new { Type = g.Key, Total = g.Sum(t => t.Amount), Count = g.Count() })
            .ToListAsync(cancellationToken);

        decimal income = rows.Where(r => r.Type == CategoryType.Income).Sum(r => r.Total);
        decimal expenses = rows.Where(r => r.Type == CategoryType.Expense).Sum(r => r.Total);
        return new PeriodTotals(income, expenses, rows.Sum(r => r.Count));
    }

    public async Task<IReadOnlyList<CategoryTotal>> GetCategoryTotalsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var rows = await InPeriod(userId, from, to)
            .GroupBy(t => new { t.CategoryId, t.Category!.Name, t.Category.Type, t.Category.Color })
            .Select(g => new
            {
                g.Key.CategoryId,
                g.Key.Name,
                g.Key.Type,
                g.Key.Color,
                Total = g.Sum(t => t.Amount),
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new CategoryTotal(r.CategoryId, r.Name, r.Type, r.Color, r.Total, r.Count)).ToList();
    }

    public async Task<IReadOnlyList<MonthlyTotal>> GetMonthlyTotalsAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        var rows = await InPeriod(userId, from, to)
            .GroupBy(t => new { t.Date.Year, t.Date.Month, t.Type })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Type, Total = g.Sum(t => t.Amount) })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new MonthlyTotal(r.Year, r.Month, r.Type, r.Total)).ToList();
    }

    public void Add(Transaction transaction) => db.Transactions.Add(transaction);

    public void Remove(Transaction transaction) => db.Transactions.Remove(transaction);

    private IQueryable<Transaction> InPeriod(Guid userId, DateOnly from, DateOnly to) =>
        db.Transactions.AsNoTracking().Where(t => t.UserId == userId && t.Date >= from && t.Date <= to);
}
