namespace Dowel;

/// <summary>Reads one page of all rows, in primary key order.</summary>
/// <typeparam name="TContract">The type each row is returned as.</typeparam>
public interface IGetPage<TContract>
{
    /// <summary>Returns a page of rows with the count of all rows.</summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of rows on a page, at least 1. The caller sets the upper bound.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="page"/> or <paramref name="pageSize"/> is below 1, or (<paramref name="page"/> - 1) *
    /// <paramref name="pageSize"/> exceeds <see cref="int.MaxValue"/>. Nothing is queried.
    /// </exception>
    Task<PagedResult<TContract>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
}
