using FinanceTracker.Application.Abstractions;
using FinanceTracker.Application.Abstractions.Persistence;
using FinanceTracker.Application.Common;
using FinanceTracker.Domain.Entities;
using FluentValidation;

namespace FinanceTracker.Application.Auth;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
}

public sealed class AuthService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    TimeProvider timeProvider,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator) : IAuthService
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        await registerValidator.ValidateAndThrowAsync(request, cancellationToken);

        string email = NormalizeEmail(request.Email);
        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            throw new ConflictException("A user with this e-mail already exists.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = passwordHasher.Hash(request.Password),
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        };

        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CreateResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        await loginValidator.ValidateAndThrowAsync(request, cancellationToken);

        User? user = await users.GetByEmailAsync(NormalizeEmail(request.Email), cancellationToken);
        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new AuthenticationFailedException();
        }

        return CreateResponse(user);
    }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private AuthResponse CreateResponse(User user)
    {
        AccessToken token = tokenService.CreateToken(user);
        return new AuthResponse(token.Token, token.ExpiresAt, new UserDto(user.Id, user.Email, user.FullName, user.CreatedAt));
    }
}
