namespace Dowel;

/// <summary>
/// The page a paged method of a generated repository is asked for: a filter type that
/// <see cref="IGetFilteredPage{TContract, TFilter}"/> takes, or the request of a hand-written method. Both values go to
/// the generated <c>ToPageAsync</c>, which throws <see cref="ArgumentOutOfRangeException"/> before querying when either
/// is below 1 or when (<see cref="Page"/> - 1) * <see cref="PageSize"/> exceeds <see cref="int.MaxValue"/>.
/// </summary>
public interface IPagedRequest
{
    /// <summary>The 1-based page number.</summary>
    int Page { get; }

    /// <summary>The number of rows on a page, at least 1. The caller sets the upper bound.</summary>
    int PageSize { get; }
}
