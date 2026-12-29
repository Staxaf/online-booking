namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Successful login response: the JWT authentication token, its lifetime and the authenticated
/// user with their role.
/// </summary>
public sealed record AuthResponse(string Token, int ExpiresInMinutes, UserResponse User);
