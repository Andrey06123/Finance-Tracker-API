using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Domain.Entities;

public class Account
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public AccountType Type { get; set; }

    /// <summary>ISO 4217 currency code, e.g. "EUR".</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// Current balance. Set once from the opening balance, afterwards changed only by
    /// creating, editing or deleting transactions.
    /// </summary>
    public decimal Balance { get; set; }

    public User? User { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
