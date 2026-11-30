# Dowel

Yet another EF Core repository package. This one writes the repository at compile time: a partial class names its entity and lists the actions it offers, and a source generator implements them as plain EF Core code in a file you can read.

```csharp
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetById<Order, int>,
    IGetPage<Order>,
    IAdd<Order, OrderValues>,
    IDeleteById<Order, int>;
```

`Order` is the type callers see, `OrderEntity` is the EF Core entity, and `ShopContext` is the `DbContext`. Nothing else is needed for these four actions.

## What is different

- The types are yours. The contract, the values a write takes and the filter a page takes are your own classes and records. There is no base entity, no base repository and no `IRepository<T>` to inherit.
- A repository offers only the actions it lists. Each action is one small interface, so a read-only repository has no `DeleteAsync` for a caller to find.
- The build checks the mapping. A contract member with no column, a written value that fits no column, or a filter of the wrong type is a compile error on the member that caused it.
- The output is ordinary EF Core. The generated file holds the LINQ queries a hand-written repository would, on your `DbContext`, and the package references no EF Core assembly of its own.
- Hand-written queries live in the same partial class. They reuse the generated `Projection`, `Rows()`, `ToPageAsync`, `ApplyFilter` and `ApplySort`, and an action you implement yourself is left alone.
- `VerifyModel` compares what the generator assumed with the model EF Core built, so a key or concurrency token configured in `OnModelCreating` is checked by a test.

## When it fits

Dowel is for a codebase that already keeps EF Core behind repositories and writes the same key lookups, pages and writes for every entity. It generates those and leaves search, reporting and anything unusual to methods you write beside them.

It generates offset pages, entities with a single primary key, and contract members that each read one column or one path through navigations. Past those limits the method is written by hand in the same class. A project that is happy calling `DbContext` directly does not need a repository package, this one included.

## Install

```
dotnet add package Dowel
```

Add the package to every project that declares a repository; the generator does not flow through a project reference. The runtime library targets .NET 8, and the generated code needs EF Core 8 or later, which the project gets from its database provider package. Building needs the .NET 9 SDK (9.0.100) or Visual Studio 17.12, or anything newer.

## Quickstart

Start from an entity and its context:

```csharp
public sealed class OrderEntity
{
    public int Id { get; set; }
    public string Reference { get; set; } = "";
    public decimal Total { get; set; }
}

public sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();
}
```

Declare what callers read and write, and the repository. Members are matched to entity properties by name:

```csharp
public sealed record Order(int Id, string Reference, decimal Total);

public sealed record OrderValues(string Reference, decimal Total);

[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetById<Order, int>,
    IGetPage<Order>,
    IAdd<Order, OrderValues>,
    IDeleteById<Order, int>;
```

Register it, then ask for the action interfaces where they are used:

```csharp
OrderRepository.Register(services);   // scoped, under each interface the class implements

public sealed class PlaceOrder(ShopContext context, IAdd<Order, OrderValues> orders)
{
    public async Task<Order> RunAsync(OrderValues values, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        Order added = await orders.AddAsync(values, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return added;
    }
}
```

A read is one call: `await orders.GetAsync(id, cancellationToken)` on `IGetById<Order, int>` returns the `Order` or `null`, and `ListAsync(page, pageSize, cancellationToken)` on `IGetPage<Order>` returns a `PagedResult<Order>` with the total count.

## Documentation

| Page | What it covers |
|---|---|
| [Reading rows](https://github.com/futurenanigans/Dowel/blob/main/docs/reads.md) | Lookups by key, pages, how the key is found, projecting into contracts and through navigations |
| [Filtered pages and counts](https://github.com/futurenanigans/Dowel/blob/main/docs/filters.md) | Filter types with equality, any-of lists, ranges and a sort column |
| [Adding, updating and deleting](https://github.com/futurenanigans/Dowel/blob/main/docs/writes.md) | Values types, transactions, concurrency checks, patches, upserts by a key from another system |
| [Your own queries](https://github.com/futurenanigans/Dowel/blob/main/docs/custom-queries.md) | Hand-written methods, `ToPageAsync`, the `ShapeQuery` hook, registration |
| [The EF Core model](https://github.com/futurenanigans/Dowel/blob/main/docs/model.md) | What the generator cannot see, `VerifyModel`, global query filters, limits |
| [Diagnostics](https://github.com/futurenanigans/Dowel/blob/main/docs/diagnostics.md) | `DWL001` to `DWL017` |
| [Building from source](https://github.com/futurenanigans/Dowel/blob/main/docs/building.md) | Build, test and pack commands, and what the tests cover |
