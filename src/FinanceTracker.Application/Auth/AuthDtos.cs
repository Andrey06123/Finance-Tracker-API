namespace FinanceTracker.Application.Auth;

public sealed record RegisterRequest(string Email, string Password, string FullName);

public sealed record LoginRequest(string Email, string Password);

public sealed record UserDto(Guid Id, string Email, string FullName, DateTime CreatedAt);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserDto User);
