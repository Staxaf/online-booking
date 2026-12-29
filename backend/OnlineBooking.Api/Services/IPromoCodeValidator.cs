using OnlineBooking.Api.Data;
using OnlineBooking.Api.Models;

namespace OnlineBooking.Api.Services;

/// <summary>The reason a promo code failed validation.</summary>
public enum PromoCodeValidationFailure
{
    /// <summary>The code is usable.</summary>
    None,

    /// <summary>No promo code with this string exists.</summary>
    NotFound,

    /// <summary>The code was deactivated by an administrator.</summary>
    Inactive,

    /// <summary>The validity period has not started yet.</summary>
    NotStarted,

    /// <summary>The validity period is over.</summary>
    Expired,

    /// <summary>The maximum total usage count is reached.</summary>
    TotalLimitReached,

    /// <summary>The per-user usage limit is reached for this user.</summary>
    UserLimitReached,
}

/// <summary>
/// The outcome of a promo code validation: the usable code on success, or the reason it
/// cannot be applied.
/// </summary>
public sealed record PromoCodeValidationResult(
    PromoCode? PromoCode,
    PromoCodeValidationFailure Failure)
{
    public bool IsValid => Failure == PromoCodeValidationFailure.None;

    /// <summary>The human-readable reason, used in API error messages.</summary>
    public string Message => Failure switch
    {
        PromoCodeValidationFailure.None => "The promo code is valid.",
        PromoCodeValidationFailure.NotFound => "Promo code not found.",
        PromoCodeValidationFailure.Inactive => "This promo code is inactive.",
        PromoCodeValidationFailure.NotStarted => "This promo code is not active yet.",
        PromoCodeValidationFailure.Expired => "This promo code is expired.",
        PromoCodeValidationFailure.TotalLimitReached => "This promo code has reached its usage limit.",
        PromoCodeValidationFailure.UserLimitReached => "You have already used this promo code the maximum number of times.",
        _ => "The promo code cannot be used.",
    };

    public static PromoCodeValidationResult Valid(PromoCode promoCode) =>
        new(promoCode, PromoCodeValidationFailure.None);

    public static PromoCodeValidationResult Failed(PromoCodeValidationFailure failure) =>
        new(null, failure);
}

/// <summary>
/// Shared promo code validation, used by the validation endpoint and by the booking
/// creation flow. Validation is read-only: it never consumes usage or changes the code.
/// </summary>
public interface IPromoCodeValidator
{
    /// <summary>
    /// Checks that a promo code exists, is active, is within its validity period and has
    /// usage left — overall and for the given user.
    /// </summary>
    /// <param name="code">The code string as entered by the user (case-insensitive).</param>
    /// <param name="userId">The user applying the code, when known.</param>
    Task<PromoCodeValidationResult> ValidateAsync(string code, int? userId, CancellationToken cancellationToken = default);
}
