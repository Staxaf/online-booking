namespace OnlineBooking.Api.Contracts;

/// <summary>
/// Pagination query parameters for list endpoints. Invalid or missing values fall back to
/// the defaults (page 1, page size 20, capped at 100).
/// </summary>
public sealed class PaginationQuery
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    /// <summary>1-based page number.</summary>
    public int? Page { get; set; }

    /// <summary>Number of items per page.</summary>
    public int? PageSize { get; set; }

    /// <summary>Returns the normalized (page, pageSize) pair.</summary>
    public (int Page, int PageSize) Normalize()
    {
        var page = Page is >= 1 ? Page.Value : DefaultPage;
        var pageSize = PageSize is >= 1 ? PageSize.Value : DefaultPageSize;
        return (page, Math.Min(pageSize, MaxPageSize));
    }
}
