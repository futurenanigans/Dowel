# Building from source

The SDK version is pinned in `global.json`. The tests target .NET 8, 9, 10 and 11, so a full run needs those runtimes; `-f net10.0` runs one.

```
dotnet build Dowel.slnx -c Release
dotnet test --project tests/Dowel.Tests -c Release
dotnet pack src/Dowel -c Release -o artifacts/packages
```

`samples/Dowel.MinSdkConsumer` builds against the packed package with the oldest supported SDK, which its own `global.json` pins, and runs one repository on SQLite. After the pack above, run it from its folder with `dotnet run -c Release -p:DowelVersion=<version>`. CI runs it on every push.

## What the tests cover

The tests run the generator over source text, and run the generated reads and writes on SQLite in memory, on each target framework with the EF Core major that matches it: EF Core 8, 9, 10 and 11. `samples/Dowel.DocsExamples` holds the examples from the README and the docs pages, and the solution build compiles them.

The SQLite tests run code the generator wrote when the test project was built, so only the tests that run the generator over source text check the generator itself. Mutation testing with Stryker.NET is run on demand, never in the build. The generator configuration is shown here, and `stryker-runtime.json` covers the `Dowel` package:

```
dotnet tool restore
cd tests/Dowel.Tests
dotnet stryker -f stryker-generator.json
```

## Run the tests on SQL Server

The same reads and writes run on SQL Server when the `DOWEL_TEST_SQLSERVER` environment variable holds a connection string to a server the login may create databases on. Each test class instance creates a database of its own and drops it afterwards. Three more tests then run that are skipped on SQLite: a `rowversion` token the database issues, and a string alternate key compared by a case-insensitive collation. CI does not run them.

```
docker run -d --name dowel-sql -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD=<password> -p 14333:1433 mcr.microsoft.com/mssql/server:2022-latest
export DOWEL_TEST_SQLSERVER="Server=127.0.0.1,14333;User Id=sa;Password=<password>;TrustServerCertificate=True"
dotnet test --project tests/Dowel.Tests -c Release
```

## Releasing

Pushing a `v<version>` tag runs `.github/workflows/release.yml`, which builds, tests and packs that version and publishes it to nuget.org through trusted publishing.
