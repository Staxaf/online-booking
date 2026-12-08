namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Public representation of a house image: identifier, URL and primary flag.
/// </summary>
public sealed record HouseImageResponse(int Id, int HouseId, string FileName, string Url, bool IsPrimary, DateTime CreatedAt);
