namespace Dowel;

/// <summary>One page of results.</summary>
/// <param name="Items">The rows on this page.</param>
/// <param name="Page">The 1-based page number.</param>
/// <param name="PageSize">The number of rows asked for per page.</param>
/// <param name="TotalCount">The number of rows on all pages.</param>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    /// <summary>The number of pages, or 0 when <see cref="PageSize"/> is not positive.</summary>
    public int TotalPages => PageSize <= 0 ? 0 : (TotalCount / PageSize) + (TotalCount % PageSize == 0 ? 0 : 1);

    /// <summary>Whether a page comes before this one.</summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>Whether a page with rows comes after this one.</summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>
    /// The 1-based number, among the rows on all pages, of the first row on this page, or 0 when the page is empty.
    /// Page 2 of 20 rows each starts at 21.
    /// </summary>
    public int FirstItem => Items.Count == 0 ? 0 : ((Page - 1) * PageSize) + 1;

    /// <summary>
    /// The 1-based number, among the rows on all pages, of the last row on this page, or 0 when the page is empty.
    /// Page 2 of 20 rows each ends at 40, or at the total count on the last page.
    /// </summary>
    public int LastItem => Items.Count == 0 ? 0 : ((Page - 1) * PageSize) + Items.Count;
}
