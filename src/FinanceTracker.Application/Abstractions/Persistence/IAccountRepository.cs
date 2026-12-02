using FinanceTracker.Domain.Entities;

namespace FinanceTracker.Application.Abstractions.Persistence;

public interface IAccountRepository
{
    Task<IReadOnlyList<Account>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Tracked account of the user, or null.</summary>
    Task<Account?> GetAsync(Guid userId, Guid accountId, CancellationToken cancellationToken = default);

    Task<bool> HasTransactionsAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>Atomically adds <paramref name="delta"/> to the balance in the database (no lost updates).</summary>
    Task AdjustBalanceAsync(Guid accountId, decimal delta, CancellationToken cancellationToken = default);

    void Add(Account account);

    void Remove(Account account);
}
