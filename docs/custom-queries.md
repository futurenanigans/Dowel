# Your own queries

The class is partial, and the file that declares it is where hand-written members go. They use the same context as the generated half and these generated members:

| Member | What it is |
|---|---|
| `Projection` | The expression that turns the entity into the contract. It is generated whenever the contract can be projected, also when no generated action uses it. |
| `Rows()` | The query every generated read and lookup starts from: the entity's `DbSet`, passed through `ShapeQuery`. |
| `ToPageAsync` | Counts and slices an ordered query into a `PagedResult<T>`, the same way a generated page does. |
| `ApplyFilter`, `ApplySort` | The conditions and the order of a [filter type](filters.md). |
| `Register` | Adds the repository to an `IServiceCollection`. |
| `VerifyModel` | Compares the generator's assumptions with [the EF Core model](model.md). |

## Add a lookup and a search page

```csharp
public sealed record OrderQuery(string? Search, int Page, int PageSize) : IPagedRequest;

[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IOrderRepository
{
    public Task<Order?> GetByNumberAsync(string number, CancellationToken cancellationToken)
    {
        return Rows()
            .Where(entity => entity.OrderNo == number)
            .Select(Projection)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PagedResult<Order>> ListAsync(OrderQuery query, CancellationToken cancellationToken)
    {
        IQueryable<OrderEntity> rows = Rows().AsNoTracking();
        if (query.Search is { } search)
        {
            rows = rows.Where(entity => entity.OrderNo.Contains(search));
        }

        return ToPageAsync(rows.OrderBy(entity => entity.Id).Select(Projection), query.Page, query.PageSize, cancellationToken);
    }
}
```

`IPagedRequest` is the shape of a page request. A request type of your own, such as `OrderQuery`, implements it and adds the conditions the method applies. `ToPageAsync` throws `ArgumentOutOfRangeException` before querying when the page or the page size is below 1, and reads the first page without `Skip`.

## Replace one generated action

An action method the class implements itself is left alone, and the other actions are still generated:

```csharp
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>, IDeleteById<Order, int>
{
    async Task<bool> IDeleteById<Order, int>.DeleteAsync(int id, CancellationToken cancellationToken)
    {
        OrderEntity? existing = await Rows().FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);
        if (existing is null)
        {
            return false;
        }

        existing.Archived = true;
        return true;
    }
}
```

The generated methods are explicit interface implementations, because two actions can share a signature. Hand-written code calls one through the interface: `((IGetById<Order, int>)this).GetAsync(id, cancellationToken)`.

## Shape every query

`Rows()` passes the `DbSet` to a partial method the class may implement:

```csharp
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context, ITenant tenant) : IGetById<Order, int>, IDeleteById<Order, int>
{
    partial void ShapeQuery(ref IQueryable<OrderEntity> query)
    {
        query = query.Where(entity => entity.TenantId == tenant.Id && !entity.Archived);
    }
}
```

The condition then applies to the reads, the existence check, the pages and counts, the lookups before an update or delete, the alternate key lookup, and the read-back of an added row. An insert and a removal go to the `DbSet` itself. When the class does not implement `ShapeQuery`, the compiler removes the call.

A condition here behaves as a global query filter does, with the consequences listed under [global query filters](model.md#global-query-filters): an upsert does not see a hidden row with its key and inserts a second one, and a delete of a hidden row returns `false`. An `Include` added here loads the navigation for the lookups that load entities. EF Core ignores it in the reads that project.

`ShapeQuery` is an instance method so that it can read the repository's own state. The generated declaration carries a `SuppressMessage` for CA1822, so an implementation that reads no instance member is not reported as a method to make static.

## Register the repository

When the project can see `IServiceCollection`, the class gets an internal static `Register(IServiceCollection)` that adds it as scoped under every interface it implements:

```csharp
OrderRepository.Register(services);
```

Interfaces without members, such as `IWriteAction`, and interfaces in `System` namespaces, such as `IDisposable`, are left out.

## Reserved names

The generated half declares `Projection`, `s_toContract`, `Register`, `ToPageAsync`, `ApplyFilter`, `ApplySort`, `VerifyModel`, `Rows` and `ShapeQuery`. A member of your own with one of these names is error `DWL015`, except the `partial void ShapeQuery` implementation.
