# Diagnostics

Each diagnostic is reported on the member, type or attribute that caused it. `DWL001` is reported on the repository class, and so is any diagnostic whose cause is declared in a referenced assembly.

| Id | Severity | Meaning |
|---|---|---|
| `DWL001` | Error | The class cannot be generated: it is not partial, is nested or generic, names no entity type, takes no `DbContext`, lists no action, or its actions return different contracts; an action needs a key or a concurrency token the entity lacks or has with another type; the contract has no public constructor or nothing to set, or contains itself; `IAdd` must read the row back and the key is composite or not visible; or an insert cannot construct the entity, which is abstract, has no parameterless constructor the repository can call, or has a `required` member the values type does not write |
| `DWL002` | Error | A contract member has no entity property |
| `DWL003` | Error | An entity property does not convert to its contract member |
| `DWL004` | Error | A written value has no settable entity property of a matching type, or is mapped to a dotted path |
| `DWL005` | Error | A filter condition matches no contract member and no entity property |
| `DWL006` | Error | A filter condition's type is not the column's type, a collection of it or a range of it, or is nullable on a column that cannot be null |
| `DWL007` | Error | A filter property is not an `Optional`, so it would be ignored |
| `DWL008` | Error | `[MapColumn]`, `[AlternateKey]`, `[NotWritten]`, `[assembly: SetOnSave]`, or `Key` or `Version` on `[GeneratedRepository]` names a member that does not exist, or `[GenerateFilter]` names no type |
| `DWL009` | Warning | An insert leaves a required column at its default |
| `DWL010` | Warning | A reference column that can be null, or one read through a nullable navigation, is read into a member that cannot be null |
| `DWL011` | Error | A values type that an insert takes has an `Optional<T>` property |
| `DWL012` | Error | A sort enum member names no contract member or entity property, or names one a query cannot sort by, or a filter type has a second sort |
| `DWL013` | Warning | A filter type has no condition and no sort |
| `DWL014` | Error | A range filter's type has no order a query can compare |
| `DWL015` | Error | A member of the class has a name the generated half declares |
| `DWL016` | Error | A filter or values interface inherits a property name from two interfaces, neither of which inherits the other |
| `DWL017` | Warning | A reference value that can be null is written to a column that cannot be null |

The warnings follow the project's `<NoWarn>` and `<WarningsAsErrors>` properties, such as `<NoWarn>$(NoWarn);DWL009</NoWarn>`. A `dotnet_diagnostic.DWL009.severity` entry in `.editorconfig` and `#pragma warning disable DWL009` do not change them.

An older compiler than the .NET 9 SDK (9.0.100) or Visual Studio 17.12 cannot load the generator (warning CS9057), and every action the repository lists is then error CS0535.
