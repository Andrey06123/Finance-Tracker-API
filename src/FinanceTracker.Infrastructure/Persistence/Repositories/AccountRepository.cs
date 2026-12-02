using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Persistence.Repositories;

internal sealed class AccountRepository(AppDbContext db) : IAccountRepository
{
    public async Task<IReadOnlyList<Account>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.Accounts.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Name)
            .ToListAsync(cancellationToken);

    public Task<Account?> GetAsync(Guid userId, Guid accountId, CancellationToken cancellationToken = default) =>
        db.Accounts.FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId, cancellationToken);

    public Task<bool> HasTransactionsAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        db.Transactions.AnyAsync(t => t.AccountId == accountId, cancellationToken);

    public async Task AdjustBalanceAsync(Guid accountId, decimal delta, CancellationToken cancellationToken = default)
    {
        if (delta == 0)
        {
            return;
        }

        // UPDATE accounts SET balance = balance + @delta: atomic in the database, safe under concurrency.
        await db.Accounts
            .Where(a => a.Id == accountId)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + delta), cancellationToken);

        // Keep an already loaded instance in sync with the database.
        Account? tracked = db.Accounts.Local.FirstOrDefault(a => a.Id == accountId);
        if (tracked is not null)
        {
            await db.Entry(tracked).ReloadAsync(cancellationToken);
        }
    }

    public void Add(Account account) => db.Accounts.Add(account);

    public void Remove(Account account) => db.Accounts.Remove(account);
}
