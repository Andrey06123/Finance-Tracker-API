using FinanceTracker.Domain.Entities;

namespace FinanceTracker.Application.Budgets;

public sealed record BudgetDto(Guid Id, Guid CategoryId, string CategoryName, int Month, int Year, decimal LimitAmount)
{
    public static BudgetDto From(Budget budget) =>
        new(budget.Id, budget.CategoryId, budget.Category?.Name ?? string.Empty, budget.Month, budget.Year, budget.LimitAmount);
}

public sealed record CreateBudgetRequest(Guid CategoryId, int Month, int Year, decimal LimitAmount);

public sealed record UpdateBudgetRequest(Guid CategoryId, int Month, int Year, decimal LimitAmount);

public sealed record BudgetStatusItem(
    Guid BudgetId,
    Guid CategoryId,
    string CategoryName,
    string CategoryColor,
    decimal LimitAmount,
    decimal Spent,
    decimal Remaining,
    decimal PercentUsed,
    bool IsOverBudget);

public sealed record BudgetStatusResponse(
    int Year,
    int Month,
    decimal TotalLimit,
    decimal TotalSpent,
    int OverBudgetCount,
    IReadOnlyList<BudgetStatusItem> Items);
