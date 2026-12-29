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

    /// <summary>Optional check-in date of the availability filter; requires <see cref="CheckOut"/>.</summary>
    public DateOnly? CheckIn { get; set; }

    /// <summary>Optional check-out date of the availability filter; requires <see cref="CheckIn"/>.</summary>
    public DateOnly? CheckOut { get; set; }

    /// <summary>
    /// Optional minimum nightly base price of the search results (inclusive).
    /// </summary>
    public decimal? MinPrice { get; set; }

    /// <summary>
    /// Optional maximum nightly base price of the search results (inclusive).
    /// </summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>Optional sorting field; the supported value is <c>price</c>.</summary>
    public string? SortBy { get; set; }

    /// <summary>Sorting direction: <c>asc</c> (default when sorting) or <c>desc</c>.</summary>
    public string? SortDir { get; set; }
}
