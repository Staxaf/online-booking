namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Public representation of a house: the main information without any private owner data.
/// The currency accompanies every price amount and the cover URL points to the primary image
/// (null when the house has no images).
/// </summary>
public sealed record HouseResponse(
    int Id,
    string Name,
    string Description,
    string Location,
    int Capacity,
    decimal BasePrice,
    string Currency,
    string? PrimaryImageUrl,
    int OwnerId,
    DateTime CreatedAt,
    DateTime UpdatedAt);
