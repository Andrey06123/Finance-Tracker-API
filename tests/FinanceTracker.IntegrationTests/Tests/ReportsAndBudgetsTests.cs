using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Application.Accounts;
using FinanceTracker.Application.Budgets;
using FinanceTracker.Application.Categories;
using FinanceTracker.Application.Reports;
using FinanceTracker.Domain.Enums;
using FinanceTracker.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.IntegrationTests.Tests;

public class ReportsAndBudgetsTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Monthly_summary_and_by_category_report()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client);
        CategoryDto salary = await CreateCategoryAsync(client, "Salary", CategoryType.Income);
        CategoryDto rent = await CreateCategoryAsync(client, "Rent", CategoryType.Expense);
        CategoryDto food = await CreateCategoryAsync(client, "Food", CategoryType.Expense);

        await CreateTransactionAsync(client, card.Id, salary.Id, 3000m, CategoryType.Income, new DateOnly(2025, 6, 1));
        await CreateTransactionAsync(client, card.Id, rent.Id, 900m, CategoryType.Expense, new DateOnly(2025, 6, 3));
        await CreateTransactionAsync(client, card.Id, food.Id, 250m, CategoryType.Expense, new DateOnly(2025, 6, 10));
        await CreateTransactionAsync(client, card.Id, food.Id, 50m, CategoryType.Expense, new DateOnly(2025, 6, 30));
        await CreateTransactionAsync(client, card.Id, food.Id, 999m, CategoryType.Expense, new DateOnly(2025, 7, 1)); // next month

        MonthlySummaryDto summary = await ReadAsync<MonthlySummaryDto>(await client.GetAsync("/api/reports/monthly-summary?year=2025&month=6"));
        Assert.Equal(3000m, summary.Income);
        Assert.Equal(1200m, summary.Expenses);
        Assert.Equal(1800m, summary.Balance);
        Assert.Equal(4, summary.TransactionCount);

        CategoryReportDto report = await ReadAsync<CategoryReportDto>(await client.GetAsync("/api/reports/by-category?from=2025-06-01&to=2025-06-30"));
        Assert.Equal(1200m, report.TotalExpenses);
        CategoryReportItem rentItem = report.Items.Single(i => i.CategoryName == "Rent");
        CategoryReportItem foodItem = report.Items.Single(i => i.CategoryName == "Food");
        Assert.Equal(75m, rentItem.Percentage);
        Assert.Equal(300m, foodItem.Total);
        Assert.Equal(2, foodItem.TransactionCount);
    }

    [Fact]
    public async Task Yearly_trend_returns_last_twelve_months_with_current_data()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client);
        CategoryDto salary = await CreateCategoryAsync(client, "Salary", CategoryType.Income);
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        await CreateTransactionAsync(client, card.Id, salary.Id, 1234m, CategoryType.Income, today);

        YearlyTrendDto trend = await ReadAsync<YearlyTrendDto>(await client.GetAsync("/api/reports/yearly-trend"));

        Assert.Equal(12, trend.Months.Count);
        TrendPoint current = trend.Months[^1];
        Assert.Equal((today.Year, today.Month), (current.Year, current.Month));
        Assert.Equal(1234m, current.Income);
        Assert.Equal(1234m, current.Net);
    }

    [Fact]
    public async Task Monthly_summary_validates_month()
    {
        HttpClient client = await CreateUserClientAsync();

        ValidationProblemDetails problem = await ReadAsync<ValidationProblemDetails>(
            await client.GetAsync("/api/reports/monthly-summary?year=2025&month=13"),
            HttpStatusCode.BadRequest);
        Assert.Contains("month", problem.Errors.Keys);
    }

    [Fact]
    public async Task Budget_crud_and_status_with_over_budget_flag()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client);
        CategoryDto food = await CreateCategoryAsync(client, "Food", CategoryType.Expense);
        CategoryDto fun = await CreateCategoryAsync(client, "Fun", CategoryType.Expense);

        BudgetDto foodBudget = await ReadAsync<BudgetDto>(
            await client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(food.Id, 9, 2025, 300m), Json), HttpStatusCode.Created);
        await ReadAsync<BudgetDto>(
            await client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(fun.Id, 9, 2025, 50m), Json), HttpStatusCode.Created);

        await CreateTransactionAsync(client, card.Id, food.Id, 120m, CategoryType.Expense, new DateOnly(2025, 9, 5));
        await CreateTransactionAsync(client, card.Id, fun.Id, 80m, CategoryType.Expense, new DateOnly(2025, 9, 6));
        await CreateTransactionAsync(client, card.Id, fun.Id, 500m, CategoryType.Expense, new DateOnly(2025, 10, 1)); // other month

        BudgetStatusResponse status = await ReadAsync<BudgetStatusResponse>(await client.GetAsync("/api/budgets/status?year=2025&month=9"));
        Assert.Equal(350m, status.TotalLimit);
        Assert.Equal(200m, status.TotalSpent);
        Assert.Equal(1, status.OverBudgetCount);
        BudgetStatusItem funStatus = status.Items.Single(i => i.CategoryName == "Fun");
        Assert.True(funStatus.IsOverBudget);
        Assert.Equal(160m, funStatus.PercentUsed);
        Assert.False(status.Items.Single(i => i.CategoryName == "Food").IsOverBudget);

        BudgetDto updated = await ReadAsync<BudgetDto>(
            await client.PutAsJsonAsync($"/api/budgets/{foodBudget.Id}", new UpdateBudgetRequest(food.Id, 9, 2025, 100m), Json));
        Assert.Equal(100m, updated.LimitAmount);

        BudgetDto[] list = await ReadAsync<BudgetDto[]>(await client.GetAsync("/api/budgets?year=2025&month=9"));
        Assert.Equal(2, list.Length);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/budgets/{foodBudget.Id}")).StatusCode);
        Assert.Single(await ReadAsync<BudgetDto[]>(await client.GetAsync("/api/budgets?year=2025&month=9")));
    }

    [Fact]
    public async Task Budget_rules_are_enforced()
    {
        HttpClient client = await CreateUserClientAsync();
        CategoryDto salary = await CreateCategoryAsync(client, "Salary", CategoryType.Income);
        CategoryDto food = await CreateCategoryAsync(client, "Food", CategoryType.Expense);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(salary.Id, 1, 2026, 100m), Json)).StatusCode);

        await client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(food.Id, 1, 2026, 100m), Json);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(food.Id, 1, 2026, 200m), Json)).StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/budgets", new CreateBudgetRequest(food.Id, 2, 2026, -1m), Json)).StatusCode);
    }
}
