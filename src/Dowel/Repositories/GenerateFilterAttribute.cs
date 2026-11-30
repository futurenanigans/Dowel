namespace Dowel;

/// <summary>
/// On a generated repository, asks for the <c>ApplyFilter</c> and <c>ApplySort</c> helpers of a filter type that no
/// generated action takes, so a hand-written method can apply the generated conditions and add its own. The filter
/// type follows the same rules as one that <see cref="IGetFilteredPage{TContract, TFilter}"/> takes.
/// </summary>
/// <param name="filter">The filter type.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class GenerateFilterAttribute(Type filter) : Attribute
{
    /// <summary>The filter type whose helpers are generated.</summary>
    public Type Filter { get; } = filter;
}
