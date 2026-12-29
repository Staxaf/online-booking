namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Query parameters of the house search endpoint. The free-text term is matched against
/// the name and the description of every house; the filter parameters (guests, dates,
/// price) combine with the search.
/// </summary>
public class HouseSearchQuery : PaginationQuery
{
    /// <summary>Optional free-text term; houses whose name or description contains it are returned.</summary>
    public string? Q { get; set; }

    /// <summary>
    /// Optional minimum number of guests the house must accommodate; only houses whose
    /// capacity is at least this number are returned.
    /// </summary>
    public int? Guests { get; set; }
}
