namespace OnlineBooking.Api.Auth;

/// <summary>JWT token settings bound from the "Api:Jwt" configuration section.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Api:Jwt";

    /// <summary>Signing key for the tokens (HS256, at least 32 characters).</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Issuer of the tokens.</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Audience of the tokens.</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>Lifetime of the tokens, in minutes.</summary>
    public int ExpiresInMinutes { get; set; } = 60;
}
