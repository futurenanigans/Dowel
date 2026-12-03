# The EF Core model

The generator sees the entity class and the attributes on the repository. It does not see `OnModelCreating`, where a key, a concurrency token, a unique index or a required column can be configured differently.

## Name what the generator cannot see

```csharp
[AlternateKey(nameof(OrderEntity.ExternalId))]
[NotWritten(nameof(OrderEntity.CreatedAt))]
[GeneratedRepository(typeof(OrderEntity), Key = nameof(OrderEntity.Number), Version = nameof(OrderEntity.Stamp))]
internal sealed partial class OrderRepository(ShopContext context) : IOrderRepository;
```

| Setting | Says |
|---|---|
| `Key` | The primary key, when it is configured only in `OnModelCreating` |
| `Version` | The concurrency token an update checks, when it is configured only there |
| `[AlternateKey]` | The property that carries a key from another system |
| `[NotWritten]` | A required column the database fills with a default, so no insert has to write it |

`[assembly: SetOnSave]` is the one setting made for the whole assembly. It names the required columns the context sets when it saves, as described under [required columns](writes.md#required-columns).

A name that is not a property of the entity is error `DWL008`.

## Check the model in a test

Every repository gets an internal static `VerifyModel(IModel)` that compares those assumptions with the model EF Core built. A test calls it with each context the repository is used with:

```csharp
[Fact]
public void OrderRepositoryMatchesTheModel()
{
    using ShopContext context = new(options);
    OrderRepository.VerifyModel(context.Model);
}
```

It throws `InvalidOperationException` listing every mismatch it finds:

- the primary key is not the single property the generated lookups use
- the `[AlternateKey]` property has no unique index or alternate key of its own, so an upsert can insert a duplicate
- the property the update checks is not a concurrency token in the model
- a column the model requires, and gives no generated or default value, is not written by an insert of `IAdd` or `IUpsertByAlternateKey`
- a column an `IUpdateById` or `IUpsertByAlternateKey` values type writes to an existing row is saved only with the insert, because the model sets its after-save behavior to `Throw` or `Ignore`

The insert check also reports a column listed with `[NotWritten]` when the model gives it no default value or default SQL. EF Core then inserts the property's CLR default explicitly, and the database default never applies. It does not report a column named by `[assembly: SetOnSave]`, because the model cannot show what the context sets when it saves.

## Global query filters

Every generated method finds its rows with a LINQ query on the entity's `DbSet`, so EF Core applies the entity's global query filters to all of them: the reads, the existence check, the lookups before an update or delete, the alternate key lookup, and the read-back of an added row.

- With a soft-delete filter, `UpsertAsync` does not see a soft-deleted row with the key and inserts a second one. A unique index on the alternate key then fails the save. `DeleteAsync` by alternate key returns `false` for that row.
- `IGetById` and `IExistsById` match the primary key alone and add no tenant condition of their own. Tenant isolation depends on a tenant query filter on the entity, or on a [`ShapeQuery`](custom-queries.md#shape-every-query) condition.
- When `AddAsync` reads the row back and the filter excludes the new row, the read throws `InvalidOperationException`.

## Limits

- A contract member reads one entity property or one path. A computed member means writing the read methods by hand.
- The generated pages are by offset. `IGetPage` sorts by primary key, and `IGetFilteredPage` by one column the caller chooses, then by primary key.
- A composite primary key is not supported. An action that needs the key is then a build error, and its method is written by hand.
- `DWL009` checks the scalar columns only. Navigations, owned types and collections are not checked.
- A column made required or given a database default only in `OnModelCreating` is not known to `DWL009`. `VerifyModel` reports what the build could not.
- The tests run the generated code on SQLite, and on SQL Server on demand, as described under [building from source](building.md#run-the-tests-on-sql-server). A consumer's database tests are what proves the generated queries on another engine.
