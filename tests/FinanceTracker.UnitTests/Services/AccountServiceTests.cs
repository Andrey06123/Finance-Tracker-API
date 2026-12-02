using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Accounts;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FinanceTracker.Domain.Enums;
using FinanceTracker.UnitTests.TestDoubles;
using FluentValidation;
using Moq;

namespace FinanceTracker.UnitTests.Services;

public class AccountServiceTests
{
    private readonly Mock<IAccountRepository> accounts = new();
    private readonly Mock<IUnitOfWork> unitOfWork = TestMocks.UnitOfWork();
    private readonly AccountService service;

    public AccountServiceTests() =>
        service = new AccountService(
            accounts.Object,
            unitOfWork.Object,
            TestMocks.CurrentUser().Object,
            new CreateAccountRequestValidator(),
            new UpdateAccountRequestValidator());

    [Fact]
    public async Task Create_assigns_current_user_and_opening_balance()
    {
        Account? saved = null;
        accounts.Setup(r => r.Add(It.IsAny<Account>())).Callback((Account a) => saved = a);

        AccountDto result = await service.CreateAsync(new CreateAccountRequest(" Savings ", AccountType.Savings, "EUR", 500.25m));

        Assert.NotNull(saved);
        Assert.Equal(TestMocks.UserId, saved.UserId);
        Assert.Equal("Savings", result.Name);
        Assert.Equal(500.25m, result.Balance);
    }

    [Theory]
    [InlineData("", "EUR")]
    [InlineData("Card", "eur")]
    [InlineData("Card", "EURO")]
    public async Task Create_with_invalid_data_throws_validation(string name, string currency)
    {
        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(new CreateAccountRequest(name, AccountType.Cash, currency, 0)));
    }

    [Fact]
    public async Task Update_does_not_change_the_balance()
    {
        var account = new Account { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Old", Currency = "EUR", Balance = 42m };
        accounts.Setup(r => r.GetAsync(TestMocks.UserId, account.Id, It.IsAny<CancellationToken>())).ReturnsAsync(account);

        AccountDto result = await service.UpdateAsync(account.Id, new UpdateAccountRequest("New", AccountType.BankCard, "USD"));

        Assert.Equal("New", result.Name);
        Assert.Equal("USD", result.Currency);
        Assert.Equal(42m, result.Balance);
    }

    [Fact]
    public async Task Delete_account_with_transactions_throws_conflict()
    {
        var account = new Account { Id = Guid.NewGuid(), UserId = TestMocks.UserId, Name = "Card" };
        accounts.Setup(r => r.GetAsync(TestMocks.UserId, account.Id, It.IsAny<CancellationToken>())).ReturnsAsync(account);
        accounts.Setup(r => r.HasTransactionsAsync(account.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(account.Id));
        accounts.Verify(r => r.Remove(It.IsAny<Account>()), Times.Never);
    }

    [Fact]
    public async Task Get_account_of_another_user_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetAsync(Guid.NewGuid()));
    }
}
