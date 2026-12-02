using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Budgets;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using FinanceTracker.UnitTests.TestDoubles;
using FluentValidation;
using Moq;

namespace FinanceTracker.UnitTests.Services;

public class BudgetServiceTests
{
    private readonly Mock<IBudgetRepository> budgets = new();
    private readonly Mock<ICategoryRepository> categories = new();
    private readonly Mock<ITransactionRepository> transactions = new();
    private readonly Mock<IUnitOfWork> unitOfWork = TestMocks.UnitOfWork();
    private readonly BudgetService service;

    private readonly Category food = new() { Id = Guid.NewGuid(), Name = "Food", Type = CategoryType.Expense, Color = "#FF0000" };
    private readonly Category fun = new() { Id = Guid.NewGuid(), Name = "Fun", Type = CategoryType.Expense, Color = "#0000FF" };
    private readonly Category salary = new() { Id = Guid.NewGuid(), Name = "Salary", Type = CategoryType.Income, Color = "#00FF00" };

    public BudgetServiceTests()
    {
        foreach (Category category in new[] { food, fun, salary })
        {
            categories.Setup(r => r.GetAsync(TestMocks.UserId, category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(category);
        }

        service = new BudgetService(
            budgets.Object,
            categories.Object,
            transactions.Object,
            unitOfWork.Object,
            TestMocks.CurrentUser().Object,
            new CreateBudgetRequestValidator(),
            new UpdateBudgetRequestValidator(),
            new YearMonthQueryValidator());
    }

    [Fact]
    public async Task Status_compares_spent_with_limit_and_flags_over_budget()
    {
        budgets.Setup(r => r.ListAsync(TestMocks.UserId, 2026, 5, It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new Budget { Id = Guid.NewGuid(), CategoryId = food.Id, Category = food, Year = 2026, Month = 5, LimitAmount = 400m },
            new Budget { Id = Guid.NewGuid(), CategoryId = fun.Id, Category = fun, Year = 2026, Month = 5, LimitAmount = 50m },
        ]);
        transactions.Setup(r => r.GetCategoryTotalsAsync(TestMocks.UserId, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 31), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new CategoryTotal(food.Id, "Food", CategoryType.Expense, "#FF0000", 300m, 7),
                new CategoryTotal(fun.Id, "Fun", CategoryType.Expense, "#0000FF", 75.50m, 2),
                new CategoryTotal(salary.Id, "Salary", CategoryType.Income, "#00FF00", 3000m, 1),
            ]);

        BudgetStatusResponse status = await service.GetStatusAsync(new YearMonthQuery { Year = 2026, Month = 5 });

        Assert.Equal(450m, status.TotalLimit);
        Assert.Equal(375.50m, status.TotalSpent);
        Assert.Equal(1, status.OverBudgetCount);

        BudgetStatusItem funItem = status.Items[0]; // sorted by percentage used
        Assert.Equal("Fun", funItem.CategoryName);
        Assert.Equal(151m, funItem.PercentUsed);
        Assert.Equal(-25.50m, funItem.Remaining);
        Assert.True(funItem.IsOverBudget);

        BudgetStatusItem foodItem = status.Items[1];
        Assert.Equal(75m, foodItem.PercentUsed);
        Assert.Equal(100m, foodItem.Remaining);
        Assert.False(foodItem.IsOverBudget);
    }

    [Fact]
    public async Task Status_of_budget_without_spending_is_zero()
    {
        budgets.Setup(r => r.ListAsync(TestMocks.UserId, 2026, 2, It.IsAny<CancellationToken>())).ReturnsAsync(
            [new Budget { Id = Guid.NewGuid(), CategoryId = food.Id, Category = food, Year = 2026, Month = 2, LimitAmount = 100m }]);
        transactions.Setup(r => r.GetCategoryTotalsAsync(TestMocks.UserId, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        BudgetStatusResponse status = await service.GetStatusAsync(new YearMonthQuery { Year = 2026, Month = 2 });

        BudgetStatusItem item = Assert.Single(status.Items);
        Assert.Equal(0m, item.Spent);
        Assert.Equal(100m, item.Remaining);
        Assert.False(item.IsOverBudget);
    }

    [Theory]
    [InlineData(2026, 0)]
    [InlineData(2026, 13)]
    [InlineData(1999, 5)]
    public async Task Status_with_invalid_month_throws_validation(int year, int month)
    {
        await Assert.ThrowsAsync<ValidationException>(() => service.GetStatusAsync(new YearMonthQuery { Year = year, Month = month }));
    }

    [Fact]
    public async Task Create_for_income_category_is_rejected()
    {
        ValidationException error = await Assert.ThrowsAsync<ValidationException>(
            () => service.CreateAsync(new CreateBudgetRequest(salary.Id, 5, 2026, 100m)));

        Assert.Contains(error.Errors, e => e.PropertyName == "CategoryId");
    }

    [Fact]
    public async Task Create_duplicate_for_same_month_throws_conflict()
    {
        budgets.Setup(r => r.ExistsAsync(TestMocks.UserId, food.Id, 2026, 5, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(new CreateBudgetRequest(food.Id, 5, 2026, 100m)));
    }

    [Fact]
    public async Task Create_saves_budget_for_current_user()
    {
        BudgetDto result = await service.CreateAsync(new CreateBudgetRequest(food.Id, 5, 2026, 250m));

        Assert.Equal("Food", result.CategoryName);
        budgets.Verify(r => r.Add(It.Is<Budget>(b => b.UserId == TestMocks.UserId && b.LimitAmount == 250m)), Times.Once);
    }
}
