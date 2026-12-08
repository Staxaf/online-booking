namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Consistent error response format returned by the API for failed requests.
/// <paramref name="Message"/> explains the failure in a human-readable way and, when input
/// validation failed, <paramref name="Errors"/> maps each invalid field to its error messages.
/// </summary>
/// <param name="Message">Human-readable error description.</param>
/// <param name="Errors">Optional mapping of invalid field names to error messages.</param>
public sealed record ErrorResponse(string Message, IDictionary<string, string[]>? Errors = null);

/// <summary>Helper factory for <see cref="ErrorResponse"/>.</summary>
public static class ErrorResponseExtensions
{
    /// <summary>Creates a validation error response with the given field errors.</summary>
    public static ErrorResponse Validation(IDictionary<string, string[]> errors, string message = "Validation failed") =>
        new(message, errors);

    /// <summary>Creates a plain error response without field details.</summary>
    public static ErrorResponse Plain(string message) =>
        new(message);
}
