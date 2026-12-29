using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for submitting a rating of a house. The booking identifies the completed stay
/// the rating belongs to; only the guest of that booking may rate the house.
/// </summary>
public sealed class CreateHouseRatingRequest
{
    /// <summary>Id of the completed stay (booking) the rating belongs to.</summary>
    [Required(ErrorMessage = "Booking id is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Booking id must be a positive number.")]
    public int? BookingId { get; set; }

    /// <summary>The rating value, from 1 (worst) to 5 (best).</summary>
    [Required(ErrorMessage = "Rating value is required.")]
    [Range(1, 5, ErrorMessage = "The rating must be a whole number between 1 and 5.")]
    public int? Value { get; set; }
}

/// <summary>A submitted rating of a house: the value and the submission moment.</summary>
public sealed record RatingSubmissionResponse(
    int Id,
    int HouseId,
    int Value,
    DateTime CreatedAt);

/// <summary>
/// The overall rating of a house: the average of all submitted ratings (rounded to two
/// decimals) and how many ratings there are. Houses without ratings report zero.
/// </summary>
public sealed record HouseRatingResponse(
    int HouseId,
    decimal Average,
    int RatingsCount);
