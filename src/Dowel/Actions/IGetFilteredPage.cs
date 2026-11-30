namespace Dowel;

/// <summary>
/// Reads one page of the rows a filter matches. Each <see cref="Optional{T}"/> property of the filter type is a
/// condition on the contract member or entity property of its name, applied only when it is set, and an
/// <see cref="Optional{T}"/> of <see cref="SortOrder{TColumn}"/> chooses the order.
/// </summary>
/// <typeparam name="TContract">The type each row is returned as.</typeparam>
/// <typeparam name="TFilter">The filter type, which carries the page and the conditions.</typeparam>
public interface IGetFilteredPage<TContract, TFilter>
    where TFilter : IPagedRequest
{
    /// <summary>
    /// Returns a page of the matching rows with the count of all matching rows. The rows are sorted by the filter's
    /// sort when it is set, then by primary key, and by primary key alone otherwise.
    /// </summary>
    /// <param name="filter">The conditions and the page. An unset condition matches every row.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <exception cref="ArgumentNullException"><paramref name="filter"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A list of values the filter matches against is set to <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The page or the page size is below 1, or the rows before the page number more than <see cref="int.MaxValue"/>.
    /// Nothing is queried.
    /// </exception>
    Task<PagedResult<TContract>> ListAsync(TFilter filter, CancellationToken cancellationToken);
}
