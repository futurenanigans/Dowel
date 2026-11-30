namespace Dowel;

/// <summary>
/// Counts the rows a filter matches, by the same conditions as <see cref="IGetFilteredPage{TContract, TFilter}"/>.
/// The filter's sort, page and page size do not change the count.
/// </summary>
/// <typeparam name="TContract">The contract of the repository the action belongs to.</typeparam>
/// <typeparam name="TFilter">The filter type, whose <see cref="Optional{T}"/> properties are the conditions.</typeparam>
public interface ICountFiltered<TContract, TFilter>
{
    /// <summary>Returns the number of rows the filter matches.</summary>
    /// <param name="filter">The conditions. An unset condition matches every row.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <exception cref="ArgumentNullException"><paramref name="filter"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A list of values the filter matches against is set to <see langword="null"/>.</exception>
    Task<int> CountAsync(TFilter filter, CancellationToken cancellationToken);
}
