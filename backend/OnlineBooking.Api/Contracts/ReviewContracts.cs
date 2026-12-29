using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for submitting a review of a house. The booking identifies the completed stay
/// the review belongs to; only the guest of that booking may review the house.
/// </summary>
public sealed class CreateHouseReviewRequest
{
    /// <summary>Id of the completed stay (booking) the review belongs to.</summary>
    [Required(ErrorMessage = "Booking id is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Booking id must be a positive number.")]
    public int? BookingId { get; set; }

    /// <summary>The review text.</summary>
    [Required(ErrorMessage = "Review text is required.")]
    [StringLength(2000, MinimumLength = 1, ErrorMessage = "The review text must be between 1 and 2000 characters.")]
    public string? Comment { get; set; }
}

/// <summary>Public information about the author of a review.</summary>
public sealed record ReviewAuthorResponse(int Id, string Name);

/// <summary>A written review of a house: the text, the author and the submission moment.</summary>
public sealed record ReviewResponse(
    int Id,
    int HouseId,
    ReviewAuthorResponse Author,
    string Comment,
    DateTime CreatedAt);
