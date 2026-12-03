using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads each values type the generated writes take into what a write sets, once per type, and an init-only column
// only for a type no update or upsert assigns to an existing row. The values types an insert takes are then checked
// against what each sets.
internal static class WriteAnalyzer
{
    public static EquatableArray<WriteModel> ReadAll(INamedTypeSymbol[] generated, EntityKeys keys, RepositoryScope scope)
    {
        OptionalValues optional = OptionalValues.Read(scope.Compilation);
        ITypeSymbol[] written = [.. generated.Select(StorageActions.ValuesOf).OfType<ITypeSymbol>().Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)];
        HashSet<ITypeSymbol> assignedToExisting = new(
            generated
                .Where(StorageActions.AssignsAnExistingRow)
                .Select(StorageActions.ValuesOf)
                .OfType<ITypeSymbol>(),
            SymbolEqualityComparer.Default);
        Dictionary<ITypeSymbol, WriteModel> writes = written.ToDictionary<ITypeSymbol, ITypeSymbol, WriteModel>(
            values => values,
            values => ValuesTypeReader.Read(values, assignedToExisting.Contains(values), scope, optional),
            SymbolEqualityComparer.Default);
        InsertChecks.Report([.. InsertChecks.Inserts(generated, writes)], keys, scope, optional);
        return new EquatableArray<WriteModel>([.. generated
            .Select(StorageActions.ValuesOf)
            .OfType<ITypeSymbol>()
            .Select(values => writes[values] with { ValuesType = Symbols.QualifiedWithoutAnnotation(values), ShortName = Symbols.Named(values) })
            .Distinct()]);
    }
}
