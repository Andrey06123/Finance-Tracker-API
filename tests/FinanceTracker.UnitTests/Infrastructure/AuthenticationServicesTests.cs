using FinanceTracker.Domain.Entities;
using FinanceTracker.Infrastructure.Authentication;
using FinanceTracker.UnitTests.TestDoubles;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinanceTracker.UnitTests.Infrastructure;

public class AuthenticationServicesTests
{
    [Fact]
    public void Bcrypt_hash_verifies_only_the_original_password()
    {
        var hasher = new BCryptPasswordHasher();

        string hash = hasher.Hash("Secret123");

        Assert.NotEqual("Secret123", hash);
        Assert.True(hasher.Verify("Secret123", hash));
        Assert.False(hasher.Verify("secret123", hash));
        Assert.False(hasher.Verify("Secret123", "not-a-bcrypt-hash"));
    }

    [Fact]
    public async Task Jwt_contains_user_claims_and_is_valid_for_the_configured_issuer_and_audience()
    {
        var now = DateTimeOffset.UtcNow;
        var options = new JwtOptions { Issuer = "issuer", Audience = "audience", SigningKey = new string('k', 40), ExpiryMinutes = 30 };
        var service = new JwtTokenService(Options.Create(options), new FixedTimeProvider(now));
        var user = new User { Id = Guid.NewGuid(), Email = "jane@example.com", FullName = "Jane" };

        var token = service.CreateToken(user);

        TokenValidationResult result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Token, new TokenValidationParameters
        {
            ValidIssuer = "issuer",
            ValidAudience = "audience",
            IssuerSigningKey = options.CreateSigningKey(),
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal(user.Id.ToString(), result.Claims[JwtRegisteredClaimNames.Sub]);
        Assert.Equal("jane@example.com", result.Claims[JwtRegisteredClaimNames.Email]);
        Assert.Equal(now.UtcDateTime.AddMinutes(30), token.ExpiresAt, TimeSpan.FromSeconds(1));
    }
}
