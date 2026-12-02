using FinanceTracker.Domain.Enums;

namespace FinanceTracker.Application.Reports;

/// <param name="Balance">Income minus expenses of the month.</param>
public sealed record MonthlySummaryDto(int Year, int Month, decimal Income, decimal Expenses, decimal Balance, int TransactionCount);

/// <param name="Percentage">Share of the category in the total of its type (income or expenses) in the period.</param>
public sealed record CategoryReportItem(
    Guid CategoryId,
    string CategoryName,
    CategoryType Type,
    string Color,
    decimal Total,
    int TransactionCount,
    decimal Percentage);

public sealed record CategoryReportDto(
    DateOnly From,
    DateOnly To,
    decimal TotalIncome,
    decimal TotalExpenses,
    IReadOnlyList<CategoryReportItem> Items);

public sealed record TrendPoint(int Year, int Month, decimal Income, decimal Expenses, decimal Net);

public sealed record YearlyTrendDto(DateOnly From, DateOnly To, IReadOnlyList<TrendPoint> Months);
