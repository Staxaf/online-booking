namespace OnlineBooking.Api.Contracts;

/// <summary>
/// The calculated cost of a stay: per-night breakdown, nights count, the total and the base
/// (pre-discount) total with the currency.
/// </summary>
public sealed record CostPreviewResponse(
    DateOnly CheckIn,
    DateOnly CheckOut,
    int NightsCount,
    IReadOnlyList<CostNightResponse> Nights,
    decimal Total,
    decimal BaseTotal,
    string Currency);

/// <summary>One night of the cost breakdown.</summary>
public sealed record CostNightResponse(DateOnly Date, decimal Price, bool IsSpecial);
