using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Application.Accounts;
using FinanceTracker.Application.Categories;
using FinanceTracker.Application.Common;
using FinanceTracker.Application.Transactions;
using FinanceTracker.Domain.Enums;
using FinanceTracker.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.IntegrationTests.Tests;

public class TransactionsTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Create_update_and_delete_keep_account_balances_consistent()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client, "Card", 1000m);
        AccountDto wallet = await CreateAccountAsync(client, "Wallet", 100m);
        CategoryDto food = await CreateCategoryAsync(client, "Food", CategoryType.Expense);
        CategoryDto salary = await CreateCategoryAsync(client, "Salary", CategoryType.Income);

        TransactionDto income = await CreateTransactionAsync(client, card.Id, salary.Id, 2500m, CategoryType.Income, new DateOnly(2026, 4, 1));
        TransactionDto expense = await CreateTransactionAsync(client, card.Id, food.Id, 120.45m, CategoryType.Expense, new DateOnly(2026, 4, 2), "Groceries");
        Assert.Equal(3379.55m, await GetBalanceAsync(client, card.Id));

        // Move the expense to the wallet and change the amount.
        TransactionDto moved = await ReadAsync<TransactionDto>(await client.PutAsJsonAsync(
            $"/api/transactions/{expense.Id}",
            new UpdateTransactionRequest(wallet.Id, food.Id, 20m, CategoryType.Expense, new DateOnly(2026, 4, 3), "Market"),
            Json));
        Assert.Equal("Wallet", moved.AccountName);
        Assert.Equal(3500m, await GetBalanceAsync(client, card.Id));
        Assert.Equal(80m, await GetBalanceAsync(client, wallet.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/transactions/{income.Id}")).StatusCode);
        Assert.Equal(1000m, await GetBalanceAsync(client, card.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/transactions/{income.Id}")).StatusCode);
    }

    [Fact]
    public async Task Failed_create_does_not_change_the_balance()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client, "Card", 500m);
        CategoryDto food = await CreateCategoryAsync(client, "Food", CategoryType.Expense);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/transactions",
            new CreateTransactionRequest(card.Id, food.Id, 10m, CategoryType.Income, new DateOnly(2026, 4, 1), null),
            Json);

        ValidationProblemDetails problem = await ReadAsync<ValidationProblemDetails>(response, HttpStatusCode.BadRequest);
        Assert.Contains("type", problem.Errors.Keys);
        Assert.Equal(500m, await GetBalanceAsync(client, card.Id));
    }

    [Fact]
    public async Task List_supports_filtering_sorting_and_pagination()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client, "Card");
        AccountDto wallet = await CreateAccountAsync(client, "Wallet");
        CategoryDto food = await CreateCategoryAsync(client, "Food", CategoryType.Expense);
        CategoryDto fun = await CreateCategoryAsync(client, "Fun", CategoryType.Expense);
        CategoryDto salary = await CreateCategoryAsync(client, "Salary", CategoryType.Income);

        for (int day = 1; day <= 10; day++)
        {
            await CreateTransactionAsync(client, card.Id, food.Id, day * 10m, CategoryType.Expense, new DateOnly(2026, 2, day));
        }

        await CreateTransactionAsync(client, wallet.Id, fun.Id, 33m, CategoryType.Expense, new DateOnly(2026, 2, 15));
        await CreateTransactionAsync(client, card.Id, salary.Id, 3000m, CategoryType.Income, new DateOnly(2026, 3, 1));

        PagedResult<TransactionDto> page = await ReadAsync<PagedResult<TransactionDto>>(
            await client.GetAsync("/api/transactions?type=Expense&from=2026-02-01&to=2026-02-28&sortBy=Amount&sortDirection=Desc&page=2&pageSize=4"));
        Assert.Equal(11, page.TotalCount);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal([60m, 50m, 40m, 33m], page.Items.Select(t => t.Amount));

        PagedResult<TransactionDto> byCategory = await ReadAsync<PagedResult<TransactionDto>>(
            await client.GetAsync($"/api/transactions?categoryId={food.Id}&from=2026-02-03&to=2026-02-05&sortBy=Date&sortDirection=Asc"));
        Assert.Equal([new DateOnly(2026, 2, 3), new DateOnly(2026, 2, 4), new DateOnly(2026, 2, 5)], byCategory.Items.Select(t => t.Date));

        PagedResult<TransactionDto> byAccount = await ReadAsync<PagedResult<TransactionDto>>(await client.GetAsync($"/api/transactions?accountId={wallet.Id}"));
        Assert.Equal("Fun", Assert.Single(byAccount.Items).CategoryName);

        PagedResult<TransactionDto> newestFirst = await ReadAsync<PagedResult<TransactionDto>>(await client.GetAsync("/api/transactions?pageSize=1"));
        Assert.Equal(new DateOnly(2026, 3, 1), Assert.Single(newestFirst.Items).Date);
    }

    [Theory]
    [InlineData("pageSize=500")]
    [InlineData("page=0")]
    [InlineData("from=2026-05-01&to=2026-04-01")]
    public async Task List_with_invalid_query_returns_400(string query)
    {
        HttpClient client = await CreateUserClientAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/transactions?{query}")).StatusCode);
    }

    [Fact]
    public async Task Concurrent_transactions_do_not_lose_balance_updates()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto card = await CreateAccountAsync(client, "Card", 0m);
        CategoryDto salary = await CreateCategoryAsync(client, "Salary", CategoryType.Income);

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            CreateTransactionAsync(client, card.Id, salary.Id, 5m, CategoryType.Income, new DateOnly(2026, 1, 1))));

        Assert.Equal(100m, await GetBalanceAsync(client, card.Id));
    }
}
