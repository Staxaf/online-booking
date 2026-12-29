using System.ComponentModel.DataAnnotations;

namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Payload for adding a house to the favorites of the authenticated user.
/// </summary>
public sealed class AddFavoriteRequest
{
    /// <summary>Id of the house to save.</summary>
    [Required(ErrorMessage = "House id is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "House id must be a positive number.")]
    public int? HouseId { get; set; }
}

/// <summary>A saved house: which house was saved and when.</summary>
public sealed record FavoriteResponse(
    int Id,
    int HouseId,
    DateTime CreatedAt);
