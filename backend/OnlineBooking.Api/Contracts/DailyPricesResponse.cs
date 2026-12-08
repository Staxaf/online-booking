namespace OnlineBooking.Api.Contracts;

/// <summary>
/// The effective price for every date of a range, together with the currency of the house.
/// </summary>
public sealed record DailyPricesResponse(string Currency, IReadOnlyList<DailyPriceResponse> Days);

/// <summary>The effective price of one date: the special price when one covers the date, the base price otherwise.</summary>
public sealed record DailyPriceResponse(DateOnly Date, decimal Price, bool IsSpecial);
