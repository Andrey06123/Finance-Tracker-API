namespace FinanceTracker.Domain.Entities;

/// <summary>Spending limit for one expense category in one calendar month.</summary>
public class Budget
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid CategoryId { get; set; }

    /// <summary>1-12.</summary>
    public int Month { get; set; }

    public int Year { get; set; }

    public decimal LimitAmount { get; set; }

    public User? User { get; set; }

    public Category? Category { get; set; }
}
