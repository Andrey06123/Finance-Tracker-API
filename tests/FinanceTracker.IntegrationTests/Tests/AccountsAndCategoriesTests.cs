using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Application.Accounts;
using FinanceTracker.Application.Categories;
using FinanceTracker.Domain.Enums;
using FinanceTracker.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.IntegrationTests.Tests;

public class AccountsAndCategoriesTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Account_crud()
    {
        HttpClient client = await CreateUserClientAsync();

        HttpResponseMessage created = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest("Wallet", AccountType.Cash, "EUR", 50.5m), Json);
        AccountDto account = await ReadAsync<AccountDto>(created, HttpStatusCode.Created);
        Assert.Equal($"/api/accounts/{account.Id}", created.Headers.Location?.AbsolutePath);

        AccountDto updated = await ReadAsync<AccountDto>(
            await client.PutAsJsonAsync($"/api/accounts/{account.Id}", new UpdateAccountRequest("Pocket", AccountType.Cash, "USD"), Json));
        Assert.Equal("Pocket", updated.Name);
        Assert.Equal(50.5m, updated.Balance);

        AccountDto[] list = await ReadAsync<AccountDto[]>(await client.GetAsync("/api/accounts"));
        Assert.Equal("Pocket", Assert.Single(list).Name);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/accounts/{account.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/accounts/{account.Id}")).StatusCode);
    }

    [Fact]
    public async Task Users_cannot_see_or_change_each_others_data()
    {
        HttpClient alice = await CreateUserClientAsync();
        HttpClient bob = await CreateUserClientAsync();
        AccountDto aliceAccount = await CreateAccountAsync(alice, "Alice card");
        CategoryDto aliceCategory = await CreateCategoryAsync(alice, "Alice food", CategoryType.Expense);

        Assert.Empty(await ReadAsync<AccountDto[]>(await bob.GetAsync("/api/accounts")));
        Assert.Empty(await ReadAsync<CategoryDto[]>(await bob.GetAsync("/api/categories")));
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/accounts/{aliceAccount.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/accounts/{aliceAccount.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await bob.PutAsJsonAsync($"/api/categories/{aliceCategory.Id}", new UpdateCategoryRequest("Hacked", CategoryType.Expense, "#000000"), Json)).StatusCode);

        // Bob cannot book a transaction on Alice's account either.
        AccountDto bobAccount = await CreateAccountAsync(bob);
        HttpResponseMessage response = await bob.PostAsJsonAsync(
            "/api/transactions",
            new { accountId = aliceAccount.Id, categoryId = aliceCategory.Id, amount = 10, type = "Expense", date = "2026-01-10" },
            Json);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1000m, await GetBalanceAsync(alice, aliceAccount.Id));
        Assert.Equal(1000m, await GetBalanceAsync(bob, bobAccount.Id));
    }

    [Fact]
    public async Task Categories_can_be_filtered_by_type_and_names_are_unique_per_type()
    {
        HttpClient client = await CreateUserClientAsync();
        await CreateCategoryAsync(client, "Salary", CategoryType.Income);
        await CreateCategoryAsync(client, "Food", CategoryType.Expense);

        CategoryDto[] income = await ReadAsync<CategoryDto[]>(await client.GetAsync("/api/categories?type=Income"));
        Assert.Equal("Salary", Assert.Single(income).Name);

        HttpResponseMessage duplicate = await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest("food", CategoryType.Expense, "#123456"), Json);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task Account_and_category_in_use_cannot_be_deleted()
    {
        HttpClient client = await CreateUserClientAsync();
        AccountDto account = await CreateAccountAsync(client);
        CategoryDto category = await CreateCategoryAsync(client, "Food", CategoryType.Expense);
        await CreateTransactionAsync(client, account.Id, category.Id, 5m, CategoryType.Expense, new DateOnly(2026, 1, 1));

        ProblemDetails accountProblem = await ReadAsync<ProblemDetails>(await client.DeleteAsync($"/api/accounts/{account.Id}"), HttpStatusCode.Conflict);
        await ReadAsync<ProblemDetails>(await client.DeleteAsync($"/api/categories/{category.Id}"), HttpStatusCode.Conflict);
        Assert.Contains("transactions", accountProblem.Detail);
    }

    [Fact]
    public async Task Invalid_account_returns_validation_errors_per_field()
    {
        HttpClient client = await CreateUserClientAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/accounts", new { name = "", type = "Cash", currency = "euro", initialBalance = 1.234 }, Json);

        ValidationProblemDetails problem = await ReadAsync<ValidationProblemDetails>(response, HttpStatusCode.BadRequest);
        Assert.Contains("name", problem.Errors.Keys);
        Assert.Contains("currency", problem.Errors.Keys);
        Assert.Contains("initialBalance", problem.Errors.Keys);
    }
}
