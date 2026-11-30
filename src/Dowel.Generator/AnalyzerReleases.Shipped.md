; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
DWL001 | Dowel | Error | Repository cannot be generated
DWL002 | Dowel | Error | Contract member has no column
DWL003 | Dowel | Error | Column does not convert to the contract member
DWL004 | Dowel | Error | Written value has no column
DWL005 | Dowel | Error | Filter condition has no column
DWL006 | Dowel | Error | Filter condition does not match its column's type
DWL007 | Dowel | Error | Filter property is not a condition
DWL008 | Dowel | Error | Mapping names a member that does not exist
DWL009 | Dowel | Warning | Insert leaves a required column at its default
DWL010 | Dowel | Warning | Nullable column is read into a non-nullable member
DWL011 | Dowel | Error | Inserted values type has an Optional property
DWL012 | Dowel | Error | Filter sort cannot be generated
DWL013 | Dowel | Warning | Filter has no condition
DWL014 | Dowel | Error | Range filter on a type without an order
DWL015 | Dowel | Error | Member name is reserved for generated code
DWL016 | Dowel | Error | Property is inherited from two interfaces
DWL017 | Dowel | Warning | Nullable value is written to a column that cannot be null
