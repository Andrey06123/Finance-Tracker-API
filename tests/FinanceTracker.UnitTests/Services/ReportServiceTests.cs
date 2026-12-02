using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Application.Reports;
using FinanceTracker.Domain.Enums;
using FinanceTracker.UnitTests.TestDoubles;
using FluentValidation;
using Moq;

namespace FinanceTracker.UnitTests.Services;

public class ReportServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 18, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<ITransactionRepository> transactions = new();
    private readonly ReportService service;

    public ReportServiceTests() =>
        service = new ReportService(
            transactions.Object,
            TestMocks.CurrentUser().Object,
            new FixedTimeProvider(Now),
            new YearMonthQueryValidator(),
            new DateRangeQueryValidator());

    [Fact]
    public async Task Monthly_summary_balance_is_income_minus_expenses()
    {
        transactions.Setup(r => r.GetTotalsAsync(TestMocks.UserId, new DateOnly(2024, 2, 1), new DateOnly(2024, 2, 29), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PeriodTotals(3000m, 1234.56m, 17));

        MonthlySummaryDto summary = await service.GetMonthlySummaryAsync(new YearMonthQuery { Year = 2024, Month = 2 });

        Assert.Equal(3000m, summary.Income);
        Assert.Equal(1234.56m, summary.Expenses);
        Assert.Equal(1765.44m, summary.Balance);
        Assert.Equal(17, summary.TransactionCount);
    }

    [Fact]
    public async Task Yearly_trend_has_twelve_months_ending_with_current_month_and_fills_gaps()
    {
        transactions.Setup(r => r.GetMonthlyTotalsAsync(TestMocks.UserId, new DateOnly(2025, 4, 1), new DateOnly(2026, 3, 31), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new MonthlyTotal(2025, 4, CategoryType.Income, 1000m),
                new MonthlyTotal(2026, 3, CategoryType.Income, 2000m),
                new MonthlyTotal(2026, 3, CategoryType.Expense, 500m),
            ]);

        YearlyTrendDto trend = await service.GetYearlyTrendAsync();

        Assert.Equal(12, trend.Months.Count);
        Assert.Equal((2025, 4), (trend.Months[0].Year, trend.Months[0].Month));
        Assert.Equal((2026, 3), (trend.Months[11].Year, trend.Months[11].Month));
        Assert.Equal(1000m, trend.Months[0].Net);
        Assert.Equal(1500m, trend.Months[11].Net);
        Assert.All(trend.Months.Skip(1).Take(10), m => Assert.Equal(0m, m.Income + m.Expenses));
    }

    [Fact]
    public async Task By_category_computes_share_within_each_type()
    {
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(2026, 1, 31);
        transactions.Setup(r => r.GetCategoryTotalsAsync(TestMocks.UserId, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new CategoryTotal(Guid.NewGuid(), "Rent", CategoryType.Expense, "#111111", 750m, 1),
                new CategoryTotal(Guid.NewGuid(), "Food", CategoryType.Expense, "#222222", 250m, 9),
                new CategoryTotal(Guid.NewGuid(), "Salary", CategoryType.Income, "#333333", 3000m, 1),
            ]);

        CategoryReportDto report = await service.GetByCategoryAsync(new DateRangeQuery { From = from, To = to });

        Assert.Equal(3000m, report.TotalIncome);
        Assert.Equal(1000m, report.TotalExpenses);
        Assert.Equal(["Salary", "Rent", "Food"], report.Items.Select(i => i.CategoryName));
        Assert.Equal([100m, 75m, 25m], report.Items.Select(i => i.Percentage));
    }

    [Fact]
    public async Task By_category_defaults_to_current_month()
    {
        transactions.Setup(r => r.GetCategoryTotalsAsync(TestMocks.UserId, It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        CategoryReportDto report = await service.GetByCategoryAsync(new DateRangeQuery());

        Assert.Equal(new DateOnly(2026, 3, 1), report.From);
        Assert.Equal(new DateOnly(2026, 3, 31), report.To);
        Assert.Empty(report.Items);
    }

    [Fact]
    public async Task By_category_with_reversed_range_throws_validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetByCategoryAsync(new DateRangeQuery { From = new DateOnly(2026, 2, 1), To = new DateOnly(2026, 1, 1) }));
    }
}
