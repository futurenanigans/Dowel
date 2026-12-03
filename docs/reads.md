# Reading rows

| Interface | What the generated method does |
|---|---|
| `IGetById<TContract, TKey>` | `GetAsync` reads one row by primary key, or returns `null` |
| `IGetByIds<TContract, TKey>` | `GetAsync` reads the rows that have one of several primary keys, in key order |
| `IGetByAlternateKey<TContract, TKey>` | `GetAsync` reads the row that carries a key from another system, or returns `null` |
| `IExistsById<TContract, TKey>` | `ExistsAsync` says whether a row has the primary key, without reading it |
| `IGetPage<TContract>` | `ListAsync` reads one page in primary key order, with the total count |

Pages chosen by a filter are under [filtered pages and counts](filters.md).

## Look up by key and list pages

```csharp
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetById<Order, int>,
    IGetByIds<Order, int>,
    IExistsById<Order, int>,
    IGetPage<Order>;

Order? order = await orders.GetAsync(42, cancellationToken);
IReadOnlyList<Order> several = await orders.GetAsync([7, 19, 1999], cancellationToken);
bool exists = await orders.ExistsAsync(42, cancellationToken);
PagedResult<Order> page = await orders.ListAsync(page: 2, pageSize: 20, cancellationToken);
```

Here `orders` is the repository through the interface of each call. A class can list the actions itself or through one interface of your own that inherits them, and the generated code is the same.

`PagedResult<T>` holds the rows, the page number, the page size and the total count. It also gives `TotalPages`, `HasPreviousPage`, `HasNextPage`, and `FirstItem` and `LastItem`, the 1-based numbers of the first and last row on the page among all rows (0 on an empty page), so a caller can show `21-40 of 133`.

`IGetByIds` returns the rows in primary key order, whatever order the keys are listed in. A key with no row is left out, a key listed twice returns its row once, and an empty list returns no row. Every key is sent to the database as one parameter list, so the caller bounds how many it passes. A `null` list throws `ArgumentNullException`.

A page throws `ArgumentOutOfRangeException` before querying when the page or the page size is below 1, or when the rows before the page number more than `int.MaxValue`.

## How the key is found

The primary key is found the way EF Core finds it from the entity class: the property `[PrimaryKey]` names, or the one marked `[Key]`, or the one named `Id`, or the one named after the type with `Id` appended.

A key configured in `OnModelCreating` is not visible to a generator, so name it on the repository:

```csharp
[GeneratedRepository(typeof(OrderEntity), Key = nameof(OrderEntity.Number))]
```

A composite primary key is not supported. An action that needs the key is then error `DWL001`, and its method is written by hand.

## Look up by a key from another system

`IGetByAlternateKey` reads the row whose `[AlternateKey]` property holds the key, the property the [sync actions](writes.md#sync-rows-from-another-system) write by:

```csharp
[AlternateKey(nameof(OrderEntity.ExternalId))]
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IGetByAlternateKey<Order, string>;

Order? order = await orders.GetAsync("crm-8050", cancellationToken);
```

The key is compared the way the sync actions compare it, so a string key is matched by the column's collation. The read queries the stored rows: a row an upsert has staged is not returned until the context has saved it. A repository without `[AlternateKey]` is error `DWL001`.

## Project into a contract

The projection builds the contract with its public constructor that takes the most parameters, and sets every other public property with a `set` or `init` accessor in an object initializer. Each constructor parameter and property reads the entity property of the same name.

`[MapColumn]` on the repository maps a name that differs:

```csharp
public sealed record Order(int Id, string Number, decimal Total);

[MapColumn(nameof(Order.Number), nameof(OrderEntity.OrderNo))]
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>;
```

A member with no entity property is error `DWL002`. A column that can be null read into a member that cannot is warning `DWL010`. A contract member reads one entity property or one path; a computed member means writing the read by hand.

## Type conversion

Two conversions sit between a table and a contract, and each has one owner.

| Step | Owner | Configured with |
|---|---|---|
| Database column to entity property | EF Core | Value converters on the model: `HasConversion`, or `ConfigureConventions` for every property of a type |
| Entity property to contract member | Dowel | Nothing. The types must already fit. |

Dowel reads the entity class, so the type of the entity property is the only type it knows for a column. A contract member can read that property when C# converts the property's type to the member's type implicitly: the same type, `int` to `long`, `T` to `T?`, a class to its base class or interface, or an `implicit operator` one of the two types declares. Anything else is error `DWL003`. The generated projection assigns the property to the member and adds no conversion of its own, so the query EF Core translates is the one you would have written. An `implicit operator` runs on the client, in the final projection of the query.

A column stored as text and wanted as an enum, a strongly typed id or a `DateOnly` is therefore a value converter on the entity property. The contract then declares the same type as the entity, and filters and sorts on that member compare values of that type.

## Read through navigations

A member whose type is another contract class is built from the navigation of its name by the same rules:

```csharp
public sealed record Customer(int Id, string Name);
public sealed record OrderLine(string Product, int Quantity);

public sealed record Order(int Id, Customer Customer, Customer? Referrer, IReadOnlyList<OrderLine> Lines);
```

- A navigation that cannot be null becomes the nested contract.
- A nullable navigation becomes `null` when there is no row, and the nested contract otherwise. The member must be nullable too.
- A collection navigation becomes a `List<T>` or an array of the nested contract, whichever the member's type accepts.

`[MapColumn]` can also name a dotted path through navigations to one row, which flattens a column into the contract:

```csharp
public sealed record Order(int Id, string CustomerName);

[MapColumn(nameof(Order.CustomerName), "Customer.Name")]
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>;
```

A path is read only. A values type cannot write to it.
