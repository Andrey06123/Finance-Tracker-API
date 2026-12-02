using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Application.Transactions;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using FinanceTracker.UnitTests.TestDoubles;
using FluentValidation;
using Moq;

namespace FinanceTracker.UnitTests.Services;

public class TransactionServiceTests
{
    private readonly Mock<ITransactionRepository> transactions = new();
    private readonly Mock<IAccountRepository> accounts = new();
    private readonly Mock<ICategoryRepository> categories = new();
    private readonly Mock<IUnitOfWork> unitOfWork = TestMocks.UnitOfWork();
    private readonly TransactionService service;

    private readonly Account card = new() { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Card", Currency = "EUR", Balance = 100m };
    private readonly Account wallet = new() { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Wallet", Currency = "EUR", Balance = 20m };
    private readonly Category salary = new() { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Salary", Type = CategoryType.Income, Color = "#00FF00" };
    private readonly Category food = new() { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Food", Type = CategoryType.Expense, Color = "#FF0000" };

    public TransactionServiceTests()
    {
        foreach (Account account in new[] { card, wallet })
        {
            accounts.Setup(r => r.GetAsync(TestMocks.UserId, account.Id, It.IsAny<CancellationToken>())).ReturnsAsync(account);
        }

        foreach (Category category in new[] { salary, food })
        {
            categories.Setup(r => r.GetAsync(TestMocks.UserId, category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(category);
        }

        service = new TransactionService(
            transactions.Object,
            accounts.Object,
            categories.Object,
            unitOfWork.Object,
            TestMocks.CurrentUser().Object,
            new CreateTransactionRequestValidator(),
            new UpdateTransactionRequestValidator(),
            new TransactionQueryValidator());
    }

    [Fact]
    public async Task Create_income_adds_transaction_and_increases_balance_in_one_db_transaction()
    {
        var request = new CreateTransactionRequest(card.Id, salary.Id, 250.50m, CategoryType.Income, new DateOnly(2026, 5, 1), "  May salary ");

        TransactionDto result = await service.CreateAsync(request);

        Assert.Equal(250.50m, result.Amount);
        Assert.Equal("Card", result.AccountName);
        Assert.Equal("Salary", result.CategoryName);
        Assert.Equal("May salary", result.Note);
        transactions.Verify(r => r.Add(It.Is<Transaction>(t => t.UserId == TestMocks.UserId && t.AccountId == card.Id && t.Amount == 250.50m)), Times.Once);
        accounts.Verify(r => r.AdjustBalanceAsync(card.Id, 250.50m, It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_expense_decreases_balance()
    {
        await service.CreateAsync(new CreateTransactionRequest(wallet.Id, food.Id, 12.30m, CategoryType.Expense, new DateOnly(2026, 5, 2), null));

        accounts.Verify(r => r.AdjustBalanceAsync(wallet.Id, -12.30m, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_with_type_different_from_category_is_rejected_without_touching_the_balance()
    {
        var request = new CreateTransactionRequest(card.Id, food.Id, 10m, CategoryType.Income, new DateOnly(2026, 5, 2), null);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(request));

        Assert.Contains(error.Errors, e => e.PropertyName == "Type");
        accounts.Verify(r => r.AdjustBalanceAsync(It.IsAny<Guid>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()), Times.Never);
        transactions.Verify(r => r.Add(It.IsAny<Transaction>()), Times.Never);
    }

    [Fact]
    public async Task Create_with_account_of_another_user_is_rejected()
    {
        var foreignAccount = Guid.NewGuid(); // repository returns null: not owned by the current user
        var request = new CreateTransactionRequest(foreignAccount, food.Id, 10m, CategoryType.Expense, new DateOnly(2026, 5, 2), null);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(request));

        Assert.Contains(error.Errors, e => e.PropertyName == "AccountId");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.234)]
    public async Task Create_with_invalid_amount_is_rejected(decimal amount)
    {
        var request = new CreateTransactionRequest(card.Id, food.Id, amount, CategoryType.Expense, new DateOnly(2026, 5, 2), null);

        ValidationException error = await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(request));

        Assert.Contains(error.Errors, e => e.PropertyName == "Amount");
    }

    [Fact]
    public async Task Update_moving_to_another_account_reverts_old_effect_and_applies_new_one()
    {
        var existing = new Transaction
        {
            Id = Guid.NewGuid(), UserId = TestMocks.UserId, AccountId = card.Id, Account = card, CategoryId = food.Id, Category = food,
            Amount = 40m, Type = CategoryType.Expense, Date = new DateOnly(2026, 5, 3),
        };
        transactions.Setup(r => r.GetAsync(TestMocks.UserId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        TransactionDto result = await service.UpdateAsync(
            existing.Id,
            new UpdateTransactionRequest(wallet.Id, food.Id, 55m, CategoryType.Expense, new DateOnly(2026, 5, 4), "moved"));

        accounts.Verify(r => r.AdjustBalanceAsync(card.Id, 40m, It.IsAny<CancellationToken>()), Times.Once);
        accounts.Verify(r => r.AdjustBalanceAsync(wallet.Id, -55m, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(wallet.Id, result.AccountId);
        Assert.Equal(55m, result.Amount);
        Assert.Equal(new DateOnly(2026, 5, 4), result.Date);
    }

    [Fact]
    public async Task Delete_reverts_the_balance()
    {
        var existing = new Transaction
        {
            Id = Guid.NewGuid(), UserId = TestMocks.UserId, AccountId = card.Id, CategoryId = salary.Id,
            Amount = 1000m, Type = CategoryType.Income, Date = new DateOnly(2026, 5, 1),
        };
        transactions.Setup(r => r.GetAsync(TestMocks.UserId, existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await service.DeleteAsync(existing.Id);

        transactions.Verify(r => r.Remove(existing), Times.Once);
        accounts.Verify(r => r.AdjustBalanceAsync(card.Id, -1000m, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Get_transaction_of_another_user_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task List_with_invalid_paging_is_rejected(int page, int pageSize)
    {
        await Assert.ThrowsAsync<ValidationException>(() => service.ListAsync(new TransactionQuery { Page = page, PageSize = pageSize }));
    }

    [Fact]
    public async Task List_maps_the_page_from_the_repository()
    {
        var query = new TransactionQuery { Page = 2, PageSize = 1, Type = CategoryType.Expense };
        var item = new Transaction { Id = Guid.NewGuid(), Account = card, Category = food, Amount = 5m, Type = CategoryType.Expense };
        transactions.Setup(r => r.QueryAsync(TestMocks.UserId, query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<Transaction>([item], 2, 1, 3));

        PagedResult<TransactionDto> page = await service.ListAsync(query);

        Assert.Equal(3, page.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.True(page.HasNextPage);
        Assert.True(page.HasPreviousPage);
        Assert.Equal("Food", Assert.Single(page.Items).CategoryName);
    }
}
