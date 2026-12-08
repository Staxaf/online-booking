namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Public representation of an account. Password hashes and other private data are never
/// part of any API response.
/// </summary>
public sealed record UserResponse(int Id, string Name, string Email, string Role, DateTime CreatedAt);
