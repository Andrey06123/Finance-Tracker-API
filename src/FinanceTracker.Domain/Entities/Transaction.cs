using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Domain.Entities;

public class Transaction
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid AccountId { get; set; }

    public Guid CategoryId { get; set; }

    /// <summary>Always positive; <see cref="Type"/> decides whether it increases or decreases the balance.</summary>
    public decimal Amount { get; set; }

    public CategoryType Type { get; set; }

    public DateOnly Date { get; set; }

    public string? Note { get; set; }

    public User? User { get; set; }

    public Account? Account { get; set; }

    public Category? Category { get; set; }

    /// <summary>The change this transaction makes to its account balance.</summary>
    public decimal BalanceEffect => Type == CategoryType.Income ? Amount : -Amount;
}
