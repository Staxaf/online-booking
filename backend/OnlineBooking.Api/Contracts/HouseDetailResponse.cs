namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Public information about the owner of a house: only the display name is shared;
/// e-mail and other private account data are never exposed.
/// </summary>
public sealed record OwnerPublicInfo(int Id, string Name);

/// <summary>
/// Detailed representation of a house as shown on its public page, with the cover URL of the
/// primary image (null when the house has no images).
/// </summary>
public sealed record HouseDetailResponse(
    int Id,
    string Name,
    string Description,
    string Location,
    int Capacity,
    decimal BasePrice,
    string Currency,
    string? PrimaryImageUrl,
    OwnerPublicInfo Owner,
    DateTime CreatedAt,
    DateTime UpdatedAt);
