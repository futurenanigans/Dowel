using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Checks the values types an insert takes, through an add or through an upsert that finds no row. An insert writes
// every column, so it must set each required one, and an Optional property that may leave one unwritten is an error.
// It also constructs the entity, which EntityConstruction checks.
internal static class InsertChecks
{
    public static void Report(Insert[] inserts, EntityKeys keys, RepositoryScope scope, OptionalValues optional)
    {
        string[] requiredMembers = EntityConstruction.RequiredMembers(scope);
        RequiredColumns.Report(scope, keys, inserts, requiredMembers);
        if (inserts.Length > 0 && EntityConstruction.WhyNotConstructible(scope) is { } reason)
        {
            scope.Diagnostics.Add(Diagnostics.CannotGenerate, Symbols.Named(scope.Repository), reason);
        }

        foreach (Insert insert in inserts)
        {
            foreach (string member in requiredMembers.Where(member => !insert.Sets(member, keys)))
            {
                scope.Diagnostics.Add(Diagnostics.CannotGenerate, Symbols.Named(scope.Repository), EntityConstruction.WhyNotSet(scope, insert.Values, member));
            }

            foreach (IPropertySymbol value in InheritedProperties.Read(insert.Values).Properties.Where(property => optional.ValueType(property.Type) is not null))
            {
                scope.Diagnostics.Add(value, Diagnostics.OptionalValueInInsert, Symbols.Named(insert.Values), value.Name);
            }
        }
    }

    public static IEnumerable<Insert> Inserts(INamedTypeSymbol[] generated, Dictionary<ITypeSymbol, WriteModel> writes)
    {
        Dictionary<ITypeSymbol, bool> onlyUpserted = new(SymbolEqualityComparer.Default);
        foreach (INamedTypeSymbol action in generated)
        {
            ActionKind kind = StorageActions.Kind(action);
            if (kind is ActionKind.Add or ActionKind.UpsertByAlternateKey && StorageActions.ValuesOf(action) is { } values)
            {
                bool before = !onlyUpserted.TryGetValue(values, out bool upserted) || upserted;
                onlyUpserted[values] = before && kind == ActionKind.UpsertByAlternateKey;
            }
        }

        return onlyUpserted.Select(insert => new Insert(insert.Key, writes[insert.Key], insert.Value));
    }
}
