namespace Dowel;

/// <summary>
/// The column a filtered page is sorted by, and the direction. A filter type that
/// <see cref="IGetFilteredPage{TContract, TFilter}"/> takes declares it as an <see cref="Optional{T}"/> property; when
/// it is unset, the page is sorted by primary key. Rows with equal values in the column come in primary key order.
/// </summary>
/// <typeparam name="TColumn">An enum whose members each name a member of the contract.</typeparam>
/// <param name="Column">The column to sort by.</param>
/// <param name="Direction">Whether the smallest or the largest value comes first.</param>
public readonly record struct SortOrder<TColumn>(TColumn Column, SortDirection Direction)
    where TColumn : struct, Enum;
