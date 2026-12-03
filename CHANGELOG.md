# Changelog

Versions follow [Semantic Versioning](https://semver.org). Before 1.0.0 a minor version may change the public API.

## 0.2.0

- `IGetByIds` reads the rows that have one of several primary keys, in key order.
- `IGetByAlternateKey` reads the row that carries the `[AlternateKey]`.
- `VerifyModel` reports a column an update or an upsert writes that the model saves only with the insert (`SetAfterSaveBehavior` of `Throw` or `Ignore`).
- The writes page shows a unit of work inside a retrying execution strategy.
- Diagnostics and `VerifyModel` messages name a generic type with its type arguments and a nested type with its containing type, such as `Drafts.Labelled<string>`.

## 0.1.0

First release.

- `[GeneratedRepository]` on a partial class implements the action interfaces it lists as EF Core code on the `DbContext` its constructor takes: `IGetById`, `IExistsById`, `IGetPage`, `IGetFilteredPage`, `ICountFiltered`, `IAdd`, `IUpdateById`, `IDeleteById`, `IUpsertByAlternateKey` and `IDeleteByAlternateKey`. An action the class implements itself is left to it.
- The generated `Projection` builds a contract type of your own from the entity, through its constructor and settable properties, nested contracts read from navigations, and `[MapColumn]` for a name that differs or a dotted path.
- Filter types of your own select rows by their `Optional<T>` properties: equality, any-of lists, `ValueRange<T>` and a `SortOrder<TColumn>`. `ApplyFilter` and `ApplySort` are generated for the class's own methods, also for a filter named with `[GenerateFilter]`.
- `IUpdateById` checks the concurrency token the caller read, and a values type with `Optional<T>` properties writes only the values set.
- `[AlternateKey]`, `[NotWritten]`, and `Key` and `Version` on `[GeneratedRepository]` name what the generator cannot see in `OnModelCreating`, and `[assembly: SetOnSave]` names the columns the context sets when it saves. `VerifyModel` compares those assumptions with the model EF Core built.
- `ToPageAsync`, `Rows()` with the `ShapeQuery` hook, and a `Register` method that adds the repository as scoped under its interfaces when `IServiceCollection` is available. `PagedResult<T>` and `IPagedRequest` are the page types.
- Diagnostics DWL001 to DWL017, described in the [diagnostics page](https://github.com/futurenanigans/Dowel/blob/main/docs/diagnostics.md).
- The runtime library targets .NET 8. The generated code is tested on .NET 8, 9, 10 and 11 with EF Core 8, 9, 10 and 11, and needs EF Core 8 or later. The generator needs the .NET 9 SDK (9.0.100), Visual Studio 17.12, or newer.
