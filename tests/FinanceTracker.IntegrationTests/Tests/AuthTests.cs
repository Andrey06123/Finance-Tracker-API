using System.Net;
using System.Net.Http.Json;
using FinanceTracker.Application.Auth;
using FinanceTracker.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.IntegrationTests.Tests;

public class AuthTests(ApiFixture fixture) : ApiTestBase(fixture)
{
    [Fact]
    public async Task Register_then_login_returns_tokens()
    {
        HttpClient client = CreateClient();
        string email = $"jane-{Guid.NewGuid():N}@example.com";

        AuthResponse registered = await ReadAsync<AuthResponse>(
            await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email.ToUpperInvariant(), "Secret123", "Jane Doe"), Json),
            HttpStatusCode.Created);
        AuthResponse loggedIn = await ReadAsync<AuthResponse>(
            await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Secret123"), Json));

        Assert.False(string.IsNullOrEmpty(registered.AccessToken));
        Assert.Equal(email, registered.User.Email);
        Assert.Equal(registered.User.Id, loggedIn.User.Id);
        Assert.True(loggedIn.ExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Register_with_existing_email_returns_409_problem()
    {
        HttpClient client = CreateClient();
        var request = new RegisterRequest($"dup-{Guid.NewGuid():N}@example.com", "Secret123", "Dup");
        await client.PostAsJsonAsync("/api/auth/register", request, Json);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/register", request, Json);

        ProblemDetails problem = await ReadAsync<ProblemDetails>(response, HttpStatusCode.Conflict);
        Assert.Equal(409, problem.Status);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Register_with_invalid_data_returns_validation_problem()
    {
        HttpResponseMessage response = await CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest("nope", "short", ""), Json);

        ValidationProblemDetails problem = await ReadAsync<ValidationProblemDetails>(response, HttpStatusCode.BadRequest);
        Assert.Contains("email", problem.Errors.Keys);
        Assert.Contains("password", problem.Errors.Keys);
        Assert.Contains("fullName", problem.Errors.Keys);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401_problem()
    {
        HttpClient client = CreateClient();
        string email = $"wrong-{Guid.NewGuid():N}@example.com";
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Secret123", "Wrong"), Json);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Secret999"), Json);

        ProblemDetails problem = await ReadAsync<ProblemDetails>(response, HttpStatusCode.Unauthorized);
        Assert.Equal("Authentication failed", problem.Title);
    }

    [Theory]
    [InlineData("/api/accounts")]
    [InlineData("/api/categories")]
    [InlineData("/api/transactions")]
    [InlineData("/api/budgets")]
    [InlineData("/api/reports/yearly-trend")]
    public async Task Protected_endpoints_require_a_token(string url)
    {
        HttpResponseMessage response = await CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy_database()
    {
        HttpResponseMessage response = await CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
