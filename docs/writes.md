# Adding, updating and deleting

| Interface | What the generated method does |
|---|---|
| `IAdd<TContract, TValues>` | `AddAsync` inserts a row and returns it with its generated key |
| `IUpdateById<TContract, TKey, TValues, TVersion>` | `UpdateAsync` changes one row, unless it changed since the caller read it, and says whether it existed |
| `IDeleteById<TContract, TKey>` | `DeleteAsync` deletes one row and says whether it existed |
| `IUpsertByAlternateKey<TContract, TKey, TValues>` | `UpsertAsync` inserts or updates the row that carries a key from another system |
| `IDeleteByAlternateKey<TContract, TKey>` | `DeleteAsync` deletes that row and says whether it existed |

A generated write stages its change on the `DbContext` and does not save, so several writes commit together in the caller's unit of work. `IAdd` is the exception, described below. The write interfaces extend `IWriteAction`, which lets a test find the code that needs a transaction.

## Values types

A write takes a values type of your own and matches each of its properties to the settable entity property of the same name. `[MapColumn]` on the repository covers a name that differs, so one attribute says where a name is stored for reads and writes.

```csharp
public sealed record OrderValues(string Number, decimal Total);

[MapColumn(nameof(OrderValues.Number), nameof(OrderEntity.OrderNo))]
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) : IAdd<Order, OrderValues>;
```

A value fits a column when C# converts its type to the entity property's type implicitly, the same rule as for [reads](reads.md#type-conversion), in the other direction. The generated write assigns the value and converts nothing; how the entity property is stored in the table is EF Core's value converter. A value with no settable entity property it fits is error `DWL004`. A property that can be null, such as `string?`, written to a reference column that cannot be null is warning `DWL017`, and the null reaches the entity. A values type that is an interface is read with the properties of its base interfaces; a name it inherits from two unrelated interfaces is error `DWL016` until the interface redeclares it with `new`.

## Add a row

```csharp
await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
Order added = await orders.AddAsync(new OrderValues("A-1001", 250m), cancellationToken);
await transaction.CommitAsync(cancellationToken);
```

`AddAsync` calls `SaveChangesAsync` to obtain the generated key. EF Core saves a context as a whole, so every change staged so far is sent with the insert, and an error in one of them comes out of `AddAsync`. Nothing is committed by it: `AddAsync` throws `InvalidOperationException` unless `context.Database.CurrentTransaction` is set, so a rollback undoes the insert with everything else. That check sees a transaction opened with `BeginTransaction` or `UseTransaction`. It does not see an ambient `TransactionScope`.

```csharp
await upserts.UpsertAsync(externalId, values, cancellationToken);   // staged
Order added = await adds.AddAsync(other, cancellationToken);        // sends the upsert and the insert
await context.SaveChangesAsync(cancellationToken);                  // sends what was staged after the add
await transaction.CommitAsync(cancellationToken);                   // nothing is kept before this line
```

The save inside `AddAsync` runs every `SaveChanges` interceptor registered on the context inside the caller's transaction. An interceptor that publishes outside the database has therefore published before the caller commits or rolls back.

The returned contract comes from the same projection as a read. When the projection reads a navigation, `AddAsync` reads the row back by its primary key, which needs a single primary key the generator can see.

## Transactions with a retrying execution strategy

A provider configured to retry, as SQL Server is with `EnableRetryOnFailure`, refuses a transaction opened outside its execution strategy: `BeginTransactionAsync` throws `InvalidOperationException`. The unit of work then runs inside the strategy, which runs it again from the start after a transient failure:

```csharp
IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();
Order added = await strategy.ExecuteAsync(
    async attempt =>
    {
        context.ChangeTracker.Clear();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(attempt);
        Order added = await orders.AddAsync(new OrderValues("A-1003", 275m), attempt);
        await context.SaveChangesAsync(attempt);
        await transaction.CommitAsync(attempt);
        return added;
    },
    cancellationToken);
```

Clearing the change tracker first keeps a second attempt from sending what the failed one staged. It also drops anything staged before the unit started, so every write of the unit is made inside the delegate. The delegate can run more than once, so a call to another service does not belong in it.

## Required columns

An insert must write every required column: a public settable entity property of a value type, `string` or `byte[]` that cannot be null. That is a value type that is not `Nullable<T>`, a reference type that is not nullable in a nullable-enabled file, or a property marked `[Required]`. These are left out:

- a property marked `[NotMapped]`, or `[DatabaseGenerated]` with an option other than `None`
- the concurrency token
- a single primary key of an integer type or `Guid`, unless it is marked `[DatabaseGenerated(DatabaseGeneratedOption.None)]`
- the alternate key, when only `IUpsertByAlternateKey` inserts the values type, because the upsert sets it from the key argument

A required column that no property of an inserted values type writes is warning `DWL009` on the values type. A column the database fills with a default is listed on the repository:

```csharp
[NotWritten(nameof(OrderEntity.CreatedAt))]
```

A column the context sets when it saves, such as an audit timestamp stamped in a `SaveChanges` override or an interceptor, is declared once for the assembly that holds the repositories. It names the interface or base class the stamped entities share:

```csharp
[assembly: SetOnSave(typeof(IAuditable))]

internal interface IAuditable
{
    DateTime CreatedAt { get; set; }
}

internal sealed class InvoiceEntity : IAuditable
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
```

Every property of `IAuditable` is then left out of `DWL009` on each entity that implements it, so no repository lists it. Property names after the type narrow the declaration to those, and the type can be one entity: `[assembly: SetOnSave(typeof(OrderEntity), nameof(OrderEntity.CreatedAt))]`. A name the type does not have is error `DWL008`. Nothing checks that the context does set the column, so a database test of the insert is what proves it.

A member declared with the C# `required` modifier must be written by the values type even when it is listed there, because the insert builds the entity with an object initializer. Leaving it unset is error `DWL001`, unless the entity's parameterless constructor is marked `[SetsRequiredMembers]`. `DWL009` checks scalar columns only, and `IUpdateById` values are not checked, because an update writes only the columns it names.

## Update a row the caller read

`IUpdateById` guards against a lost update. The entity marks one property as EF Core's concurrency token with `[ConcurrencyCheck]` or `[Timestamp]`, the contract carries it, and the caller passes back the value it read:

```csharp
public sealed record Order(int Id, string Reference, byte[] Version);

[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetById<Order, int>,
    IUpdateById<Order, int, OrderValues, byte[]>;

bool found = await orders.UpdateAsync(order.Id, new OrderValues("A-1002", 300m), order.Version, cancellationToken);
await context.SaveChangesAsync(cancellationToken);   // throws DbUpdateConcurrencyException when the row changed
```

`UpdateAsync` returns `false` when no row has the key. Otherwise it stages the new values and the expected version, and the save throws `DbUpdateConcurrencyException` when the row has changed since or is gone. The values are written even when they equal the stored ones, so the check always runs.

A token configured only in `OnModelCreating` is not visible to the generator, so name it on the repository: `[GeneratedRepository(typeof(OrderEntity), Version = nameof(OrderEntity.Stamp))]`. The named property is then the token the update checks and a column no insert has to write.

## Patch some columns

A property of type `Optional<T>` in a values type that `IUpdateById` takes is written only when it is set:

```csharp
public sealed class OrderPatch
{
    public Optional<string> Reference { get; init; }
    public Optional<string?> Note { get; init; }
}

await updates.UpdateAsync(id, new OrderPatch { Note = null }, version, cancellationToken);   // writes Note only
```

`default` is unset, and a value of `T`, `null` included, converts to a set one. `T` is matched to the column by the same rules as a plain property, and `[MapColumn]` applies.

When the values type has no plain property and the patch sets nothing, nothing is staged and no save would check the version. `UpdateAsync` then compares the loaded row's token with `expectedVersion` itself, comparing a `byte[]` token by content, and throws `DbUpdateConcurrencyException` at once when they differ.

An insert writes every column, so an `Optional<T>` property in a values type that `IAdd` or `IUpsertByAlternateKey` takes is error `DWL011`. Dowel has no serializer support for `Optional<T>`: an API binds the request body to a type of its own and maps it to the values type, or registers its own converter.

## Delete a row

```csharp
bool existed = await orders.DeleteAsync(42, cancellationToken);
await context.SaveChangesAsync(cancellationToken);
```

The method loads the row and stages its removal, so `SaveChanges` interceptors see the delete.

## Sync rows from another system

The alternate key is the entity property that carries the other system's key, named on the repository. An upsert inserts the row when no row has the key and updates it otherwise:

```csharp
[AlternateKey(nameof(OrderEntity.ExternalId))]
[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetByAlternateKey<Order, string>,
    IUpsertByAlternateKey<Order, string, OrderValues>,
    IDeleteByAlternateKey<Order, string>;

Order? stored = await orders.GetAsync("crm-8050", cancellationToken);
await orders.UpsertAsync("crm-7731", values, cancellationToken);
bool existed = await orders.DeleteAsync("crm-9001", cancellationToken);
await context.SaveChangesAsync(cancellationToken);
```

The upsert and the delete look among the inserts the context has staged before they query, so two upserts of one key in a unit of work change one row, and a delete takes a staged insert back out. [`IGetByAlternateKey`](reads.md#look-up-by-a-key-from-another-system) reads stored rows only. Staged rows are compared in memory, so two string keys that differ only by case are two rows there even when the database's collation would call them one.

The row is found with `==` on the key, or with `Equals` when the key is a struct that declares no public `==` taking the struct on both sides. For a string key, the database compares the strings by the column's collation, so the lookup is case-insensitive where the collation is. The property needs a unique index, which [VerifyModel](model.md#check-the-model-in-a-test) checks.

## Writes of your own

A write of your own in the same class follows the same rule when it stages its change on the context. `ExecuteDeleteAsync` and `ExecuteUpdateAsync` do not: they send their statement at once, outside the change tracker, so `SaveChanges` interceptors do not see them, no concurrency token is checked, and they are kept only if a transaction around them commits.
