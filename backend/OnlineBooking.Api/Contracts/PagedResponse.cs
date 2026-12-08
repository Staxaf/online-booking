namespace OnlineBooking.Api.Contracts;

/// <summary>
/// A page of results together with pagination information.
/// </summary>
/// <typeparam name="T">Type of the page items.</typeparam>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages)
{
    /// <summary>True when the current page is the last one.</summary>
    public bool HasNext => Page < TotalPages;
}
