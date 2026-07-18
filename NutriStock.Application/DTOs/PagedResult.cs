namespace NutriStock.Application.DTOs;

/// <summary>
/// Standard wrapper for any paginated list. Mobile clients consume:
///   • items       — the slice of rows for the current page
///   • totalCount  — total matching rows (for "X of Y" UI labels)
///   • page        — 1-based current page index
///   • pageSize    — rows-per-page used to compute this slice
///   • totalPages  — ceil(totalCount / pageSize)
///   • hasMore     — convenience flag the infinite-scroll list reads to decide
///                   whether to keep firing onEndReached
/// </summary>
public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
    public bool HasMore { get; set; }

    /// <summary>
    /// Factory that fills in the derived fields (TotalPages, HasMore) so call
    /// sites can't get them out of sync with TotalCount/Page/PageSize.
    /// </summary>
    public static PagedResult<T> Create(List<T> items, int totalCount, int page, int pageSize)
    {
        var safePageSize = pageSize > 0 ? pageSize : 1;
        var totalPages = (int)Math.Ceiling(totalCount / (double)safePageSize);
        return new PagedResult<T>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            HasMore = page < totalPages
        };
    }
}
