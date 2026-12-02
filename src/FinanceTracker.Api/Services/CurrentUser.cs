using System.Security.Claims;
using FinanceTracker.Application.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FinanceTracker.Api.Services;

/// <summary>Reads the user id from the "sub" claim of the validated JWT.</summary>
internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId
    {
        get
        {
            string? subject = accessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return Guid.TryParse(subject, out Guid id)
                ? id
                : throw new UnauthorizedAccessException("The request is not authenticated.");
        }
    }
}
