using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Enums;
using FluentValidation;

namespace FinanceTracker.Application.Reports;

public interface IReportService
{
    Task<MonthlySummaryDto> GetMonthlySummaryAsync(YearMonthQuery query, CancellationToken cancellationToken = default);

    Task<CategoryReportDto> GetByCategoryAsync(DateRangeQuery query, CancellationToken cancellationToken = default);

    /// <summary>Income vs. expenses for the last 12 months, the current month included (oldest first).</summary>
    Task<YearlyTrendDto> GetYearlyTrendAsync(CancellationToken cancellationToken = default);
}

/// <remarks>
/// Amounts are summed as recorded, regardless of the account currency; use accounts of one currency
/// for meaningful totals.
/// </remarks>
public sealed class ReportService(
    ITransactionRepository transactions,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IValidator<YearMonthQuery> monthValidator,
    IValidator<DateRangeQuery> rangeValidator) : IReportService
{
    public async Task<MonthlySummaryDto> GetMonthlySummaryAsync(YearMonthQuery query, CancellationToken cancellationToken = default)
    {
        await monthValidator.ValidateAndThrowAsync(query, cancellationToken);

        PeriodTotals totals = await transactions.GetTotalsAsync(currentUser.UserId, query.FirstDay(), query.LastDay(), cancellationToken);
        return new MonthlySummaryDto(query.Year, query.Month, totals.Income, totals.Expenses, totals.Income - totals.Expenses, totals.Count);
    }

    public async Task<CategoryReportDto> GetByCategoryAsync(DateRangeQuery query, CancellationToken cancellationToken = default)
    {
        await rangeValidator.ValidateAndThrowAsync(query, cancellationToken);

        DateOnly today = Today();
        DateOnly from = query.From ?? new DateOnly(today.Year, today.Month, 1);
        DateOnly to = query.To ?? from.AddMonths(1).AddDays(-1);
        if (to < from)
        {
            throw ValidationErrors.For(nameof(DateRangeQuery.To), "'to' must not be earlier than 'from'.");
        }

        IReadOnlyList<CategoryTotal> totals = await transactions.GetCategoryTotalsAsync(currentUser.UserId, from, to, cancellationToken);
        decimal income = totals.Where(t => t.Type == CategoryType.Income).Sum(t => t.Total);
        decimal expenses = totals.Where(t => t.Type == CategoryType.Expense).Sum(t => t.Total);

        List<CategoryReportItem> items = totals
            .Select(t =>
            {
                decimal typeTotal = t.Type == CategoryType.Income ? income : expenses;
                decimal percentage = typeTotal == 0 ? 0 : Math.Round(t.Total / typeTotal * 100, 2, MidpointRounding.AwayFromZero);
                return new CategoryReportItem(t.CategoryId, t.CategoryName, t.Type, t.Color, t.Total, t.Count, percentage);
            })
            .OrderBy(i => i.Type)
            .ThenByDescending(i => i.Total)
            .ThenBy(i => i.CategoryName)
            .ToList();

        return new CategoryReportDto(from, to, income, expenses, items);
    }

    public async Task<YearlyTrendDto> GetYearlyTrendAsync(CancellationToken cancellationToken = default)
    {
        DateOnly today = Today();
        var currentMonth = new DateOnly(today.Year, today.Month, 1);
        DateOnly from = currentMonth.AddMonths(-11);
        DateOnly to = currentMonth.AddMonths(1).AddDays(-1);

        IReadOnlyList<MonthlyTotal> totals = await transactions.GetMonthlyTotalsAsync(currentUser.UserId, from, to, cancellationToken);

        var months = new List<TrendPoint>(12);
        for (int i = 0; i < 12; i++)
        {
            DateOnly month = from.AddMonths(i);
            decimal income = totals.Where(t => t.Year == month.Year && t.Month == month.Month && t.Type == CategoryType.Income).Sum(t => t.Total);
            decimal expenses = totals.Where(t => t.Year == month.Year && t.Month == month.Month && t.Type == CategoryType.Expense).Sum(t => t.Total);
            months.Add(new TrendPoint(month.Year, month.Month, income, expenses, income - expenses));
        }

        return new YearlyTrendDto(from, to, months);
    }

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
}
