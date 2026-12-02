using FluentValidation;
using FluentValidation.Results;

namespace FinanceTracker.Application.Common;

/// <summary>The resource does not exist or belongs to another user (HTTP 404).</summary>
public sealed class NotFoundException(string resource, object key)
    : Exception($"{resource} '{key}' was not found.");

/// <summary>The request conflicts with the current state, e.g. a duplicate (HTTP 409).</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>Wrong e-mail or password (HTTP 401).</summary>
public sealed class AuthenticationFailedException() : Exception("Invalid e-mail or password.");

public static class ValidationErrors
{
    /// <summary>Validation error for one property, reported like the validators' own errors (HTTP 400).</summary>
    public static ValidationException For(string property, string message) =>
        new([new ValidationFailure(property, message)]);
}
