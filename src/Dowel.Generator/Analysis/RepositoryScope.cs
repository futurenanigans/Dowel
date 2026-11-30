using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

// What every part of reading one repository class works against: the class, its entity, the names mapped on it, the
// compilation that classifies conversions, and where diagnostics go.
internal sealed record RepositoryScope(
    INamedTypeSymbol Repository,
    ITypeSymbol Entity,
    ColumnMaps Columns,
    Compilation Compilation,
    DiagnosticBag Diagnostics);
