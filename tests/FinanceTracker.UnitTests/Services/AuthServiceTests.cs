using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Auth;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FinanceTracker.UnitTests.TestDoubles;
using FluentValidation;
using Moq;

namespace FinanceTracker.UnitTests.Services;

public class AuthServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository> users = new();
    private readonly Mock<IUnitOfWork> unitOfWork = TestMocks.UnitOfWork();
    private readonly Mock<IPasswordHasher> hasher = new();
    private readonly Mock<ITokenService> tokens = new();
    private readonly AuthService service;

    public AuthServiceTests()
    {
        hasher.Setup(h => h.Hash(It.IsAny<string>())).Returns((string p) => "hash:" + p);
        hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns((string p, string h) => h == "hash:" + p);
        tokens.Setup(t => t.CreateToken(It.IsAny<User>())).Returns(new AccessToken("jwt", Now.UtcDateTime.AddHours(1)));

        service = new AuthService(
            users.Object,
            unitOfWork.Object,
            hasher.Object,
            tokens.Object,
            new FixedTimeProvider(Now),
            new RegisterRequestValidator(),
            new LoginRequestValidator());
    }

    [Fact]
    public async Task Register_stores_normalized_email_and_hashed_password()
    {
        User? saved = null;
        users.Setup(r => r.Add(It.IsAny<User>())).Callback((User u) => saved = u);

        AuthResponse response = await service.RegisterAsync(new RegisterRequest("  Jane.Doe@Example.COM ", "Secret123", " Jane Doe "));

        Assert.NotNull(saved);
        Assert.Equal("jane.doe@example.com", saved.Email);
        Assert.Equal("hash:Secret123", saved.PasswordHash);
        Assert.Equal("Jane Doe", saved.FullName);
        Assert.Equal(Now.UtcDateTime, saved.CreatedAt);
        Assert.Equal("jwt", response.AccessToken);
        Assert.Equal(saved.Id, response.User.Id);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_with_existing_email_throws_conflict()
    {
        users.Setup(r => r.EmailExistsAsync("jane@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => service.RegisterAsync(new RegisterRequest("Jane@example.com", "Secret123", "Jane")));
        users.Verify(r => r.Add(It.IsAny<User>()), Times.Never);
    }

    [Theory]
    [InlineData("not-an-email", "Secret123", "Jane")]
    [InlineData("jane@example.com", "short1", "Jane")]
    [InlineData("jane@example.com", "onlyletters", "Jane")]
    [InlineData("jane@example.com", "12345678", "Jane")]
    [InlineData("jane@example.com", "Secret123", "")]
    public async Task Register_with_invalid_data_throws_validation(string email, string password, string fullName)
    {
        await Assert.ThrowsAsync<ValidationException>(() => service.RegisterAsync(new RegisterRequest(email, password, fullName)));
    }

    [Fact]
    public async Task Login_with_correct_password_returns_token()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "jane@example.com", PasswordHash = "hash:Secret123", FullName = "Jane" };
        users.Setup(r => r.GetByEmailAsync("jane@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        AuthResponse response = await service.LoginAsync(new LoginRequest("JANE@example.com", "Secret123"));

        Assert.Equal("jwt", response.AccessToken);
        Assert.Equal(user.Id, response.User.Id);
    }

    [Fact]
    public async Task Login_with_wrong_password_fails()
    {
        var user = new User { Id = Guid.NewGuid(), Email = "jane@example.com", PasswordHash = "hash:Secret123" };
        users.Setup(r => r.GetByEmailAsync("jane@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync(new LoginRequest("jane@example.com", "Wrong123")));
    }

    [Fact]
    public async Task Login_with_unknown_email_fails_the_same_way()
    {
        await Assert.ThrowsAsync<AuthenticationFailedException>(() => service.LoginAsync(new LoginRequest("nobody@example.com", "Secret123")));
    }
}
