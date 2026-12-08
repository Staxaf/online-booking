namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Public representation of a house: the main information without any private owner data.
/// The currency accompanies every price amount.
/// </summary>
public sealed record HouseResponse(
    int Id,
    string Name,
    string Description,
    string Location,
    int Capacity,
    decimal BasePrice,
    string Currency,
    int OwnerId,
    DateTime CreatedAt,
    DateTime UpdatedAt);
