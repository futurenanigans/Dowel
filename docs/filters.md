# Filtered pages and counts

| Interface | What the generated method does |
|---|---|
| `IGetFilteredPage<TContract, TFilter>` | `ListAsync` reads one page of the rows a filter matches, in the order it asks for, with their count |
| `ICountFiltered<TContract, TFilter>` | `CountAsync` counts the rows a filter matches |

The filter is a type of your own. The type of each property says what it does.

## Filter and sort a page

```csharp
public enum OrderColumn { PlacedAt, Total, CustomerName }

public sealed record OrderFilter(int Page, int PageSize) : IPagedRequest
{
    public Optional<OrderStatus> Status { get; init; }
    public Optional<string?> Note { get; init; }
    public Optional<IReadOnlyList<int>> Id { get; init; }
    public Optional<ValueRange<decimal>> Total { get; init; }
    public Optional<string> CustomerName { get; init; }
    public Optional<SortOrder<OrderColumn>> Sort { get; init; }
}

[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetFilteredPage<Order, OrderFilter>,
    ICountFiltered<Order, OrderFilter>;

PagedResult<Order> page = await orders.ListAsync(
    new OrderFilter(1, 20)
    {
        Status = OrderStatus.Open,
        Total = new ValueRange<decimal>(100m, null),
        Sort = new SortOrder<OrderColumn>(OrderColumn.PlacedAt, SortDirection.Descending),
    },
    cancellationToken);
```

An unset property adds no condition, so a filter with nothing set reads every row.

## Conditions

| Property type | A set value matches the rows where |
|---|---|
| `Optional<T>` | the column equals the value. A set `null` asks for `IS NULL`. |
| `Optional<C>`, where `C` is a collection of `T` other than `string` | the column equals one of the values. An empty list matches no row. A `null` list throws `ArgumentException` naming the property, before any query. |
| `Optional<ValueRange<T>>` | the column lies between `Min` and `Max`, both included. A `null` bound is open, and a row whose column is null matches no bound. A `Min` above `Max` matches no row. |

`T` is the type of the entity property, nullable or not, as described under [type conversion](reads.md#type-conversion). A nullable `T` on a column that cannot be null is error `DWL006`, because the null it allows never matches. A range takes a number, `char`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan` or an enum.

A property is matched by name, without case, to a contract member the projection sets, and reads that member's column or `[MapColumn]` path. In the example, `CustomerName` filters on `Customer.Name` when the repository maps it there. A name no contract member has goes to the entity property of that name.

Any property that is not an `Optional`, other than `Page` and `PageSize`, is error `DWL007`, so a value set on a filter is never silently ignored.

## Sorting and paging

`Optional<SortOrder<TColumn>>` is the sort, where `TColumn` is an enum whose members name contract members the same way a condition does. The page is ordered by the chosen column in the chosen direction, then by primary key ascending, so rows with equal values keep one order from page to page. An unset sort orders by primary key. A column or direction that is not a member of its enum throws `ArgumentOutOfRangeException`. A filter type has at most one sort, and `CountAsync` ignores it.

`Page` and `PageSize` are the page when the filter type implements `IPagedRequest`, which `IGetFilteredPage` requires and `ICountFiltered` does not. `IGetFilteredPage` needs a single primary key the generator can see, as `IGetPage` does. `ICountFiltered` needs none.

A filter type that is an interface is read with the properties of its base interfaces. A name it inherits from two interfaces, neither of which inherits the other, is error `DWL016` until the filter interface redeclares it with `new`.

## Add a condition the filter cannot express

Each filter type used by a generated action gets one private `ApplyFilter(IQueryable<TEntity>, TFilter)`, and an `ApplySort` with the same parameters when the entity has a single visible key. A method of your own in the class can call them. A filter type that no generated action takes gets them when the repository names it with `[GenerateFilter]`:

```csharp
[GenerateFilter(typeof(OrderFilter))]
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>
{
    public Task<PagedResult<Order>> SearchAsync(OrderFilter filter, string? text, CancellationToken cancellationToken)
    {
        IQueryable<OrderEntity> rows = ApplyFilter(Rows(), filter);
        if (text is not null)
        {
            rows = rows.Where(entity => entity.Note != null && entity.Note.Contains(text));
        }

        return ToPageAsync(ApplySort(rows, filter).Select(Projection), filter.Page, filter.PageSize, cancellationToken);
    }
}
```

A filter compares a column with a value, a list of values or a range. Text search, conditions joined by or, a sort on several chosen columns, and a request type that already exists in another shape are methods of your own, as under [your own queries](custom-queries.md).

## Binding a filter from a request

Dowel has no serializer support for `Optional<T>`, `SortOrder<TColumn>` or `ValueRange<T>`. An API binds the request to a type of its own and maps it to the filter type, or registers its own converter.
