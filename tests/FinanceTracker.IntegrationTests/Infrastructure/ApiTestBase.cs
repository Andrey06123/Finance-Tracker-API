using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinanceTracker.Application.Accounts;
using FinanceTracker.Application.Auth;
using FinanceTracker.Application.Categories;
using FinanceTracker.Application.Transactions;
using FinanceTracker.Domain.Enums;

namespace FinanceTracker.IntegrationTests.Infrastructure;

[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(ApiFixture fixture)
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected ApiFixture Fixture { get; } = fixture;

    protected HttpClient CreateClient() => Fixture.Factory.CreateClient();

    /// <summary>Registers a fresh user and returns a client that sends its access token.</summary>
    protected async Task<HttpClient> CreateUserClientAsync()
    {
        HttpClient client = CreateClient();
        string email = $"user-{Guid.NewGuid():N}@example.com";
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Secret123", "Test User"), Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        AuthResponse auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {expected} but got {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }

    protected static async Task<AccountDto> CreateAccountAsync(HttpClient client, string name = "Card", decimal initialBalance = 1000m) =>
        await ReadAsync<AccountDto>(
            await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(name, AccountType.BankCard, "EUR", initialBalance), Json),
            HttpStatusCode.Created);

    protected static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name, CategoryType type) =>
        await ReadAsync<CategoryDto>(
            await client.PostAsJsonAsync("/api/categories", new CreateCategoryRequest(name, type, "#336699"), Json),
            HttpStatusCode.Created);

    protected static async Task<TransactionDto> CreateTransactionAsync(
        HttpClient client, Guid accountId, Guid categoryId, decimal amount, CategoryType type, DateOnly date, string? note = null) =>
        await ReadAsync<TransactionDto>(
            await client.PostAsJsonAsync("/api/transactions", new CreateTransactionRequest(accountId, categoryId, amount, type, date, note), Json),
            HttpStatusCode.Created);

    protected static async Task<decimal> GetBalanceAsync(HttpClient client, Guid accountId) =>
        (await ReadAsync<AccountDto>(await client.GetAsync($"/api/accounts/{accountId}"))).Balance;
}
