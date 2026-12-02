namespace FinanceTracker.Domain.Enums;

/// <summary>
/// Kind of money movement. Used both by categories and by transactions:
/// a transaction must have the same type as its category.
/// </summary>
public enum CategoryType
{
    Income = 0,
    Expense = 1,
}
