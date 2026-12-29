namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Query parameters of the house search endpoint. The free-text term is matched against
/// the name and the description of every house; the filter parameters defined by the
/// separate filter tasks (guests, dates, price) combine with it.
/// </summary>
public class HouseSearchQuery : PaginationQuery
{
    /// <summary>Optional free-text term; houses whose name or description contains it are returned.</summary>
    public string? Q { get; set; }
}
