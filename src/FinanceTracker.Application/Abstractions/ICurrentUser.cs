namespace FinanceTracker.Application.Abstractions;

/// <summary>The authenticated user of the current request.</summary>
public interface ICurrentUser
{
    /// <summary>Id of the authenticated user. Throws when the request is anonymous.</summary>
    Guid UserId { get; }
}
