using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Says which actions the keys KeyAnalyzer found cannot support: an action that looks rows up by a key needs a single
// key of the type it asks for, an update also needs the concurrency token, and an insert that reads its row back
// through a navigation needs a single key to find it by.
internal static class KeyFit
{
    public static void Report(RepositoryScope scope, INamedTypeSymbol[] generated, EntityKeys keys, ProjectionModel? projection)
    {
        foreach (INamedTypeSymbol action in generated)
        {
            if (WhyNotSupported(action, keys) is { } reason)
            {
                scope.Diagnostics.Add(Diagnostics.CannotGenerate, Symbols.Named(scope.Repository), reason);
            }
        }

        if (projection is not { ReadsNavigations: true })
        {
            return;
        }

        foreach (INamedTypeSymbol action in generated.Where(action => StorageActions.Kind(action) == ActionKind.Add))
        {
            if (WhyAddCannotReadBack(action, keys) is { } reason)
            {
                scope.Diagnostics.Add(Diagnostics.CannotGenerate, Symbols.Named(scope.Repository), reason);
            }
        }
    }

    public static string? WhyNotSupported(INamedTypeSymbol action, EntityKeys keys)
    {
        return StorageActions.KeyNeedOf(action) switch
        {
            KeyNeed.AlternateKey => WhyAlternateKeyDoesNotFit(action, keys),
            KeyNeed.PrimaryKeyAndVersion => WhyPrimaryKeyDoesNotFit(action, keys, comparesKey: true) ?? WhyVersionDoesNotFit(action, keys),
            KeyNeed.PrimaryKey => WhyPrimaryKeyDoesNotFit(action, keys, comparesKey: true),
            KeyNeed.PrimaryKeyToOrderBy => WhyPrimaryKeyDoesNotFit(action, keys, comparesKey: false),
            _ => null,
        };
    }

    public static string? WhyAddCannotReadBack(INamedTypeSymbol action, EntityKeys keys)
    {
        string? missing = keys.IsComposite ? "has a composite key" : keys.Key is null ? "has no key the generator can see" : null;
        return missing is null
            ? null
            : $"{action.Name} reads the added row back because its contract reads through a navigation, and '{Symbols.Named(keys.Entity)}' {missing}; implement AddAsync by hand";
    }

    private static string? WhyAlternateKeyDoesNotFit(INamedTypeSymbol action, EntityKeys keys)
    {
        return keys.AlternateKey switch
        {
            null => $"{action.Name} needs an [AlternateKey] on the repository",
            { } property when !HasType(property, StorageActions.KeyOf(action)) => $"{action.Name} asks for another key type than '{property.Name}' has",
            _ => null,
        };
    }

    private static string? WhyPrimaryKeyDoesNotFit(INamedTypeSymbol action, EntityKeys keys, bool comparesKey)
    {
        return keys switch
        {
            { IsComposite: true } => $"'{Symbols.Named(keys.Entity)}' has a composite key, which {action.Name} does not support; implement its method by hand",
            { Key: null } => $"'{Symbols.Named(keys.Entity)}' has no key the generator can see, which {action.Name} needs; name it Id, mark it [Key] or [PrimaryKey], or set Key on [GeneratedRepository]",
            { Key: { } property } when comparesKey && !HasType(property, StorageActions.KeyOf(action)) => $"{action.Name} asks for another key type than '{property.Name}' has",
            _ => null,
        };
    }

    private static string? WhyVersionDoesNotFit(INamedTypeSymbol action, EntityKeys keys)
    {
        return keys.Version switch
        {
            null => $"'{Symbols.Named(keys.Entity)}' has no concurrency token the generator can see, which {action.Name} needs to tell that a row changed; mark it [ConcurrencyCheck] or [Timestamp], or set Version on [GeneratedRepository]",
            { } property when !SymbolEqualityComparer.Default.Equals(property.Type, StorageActions.VersionOf(action)) => $"{action.Name} asks for another version type than '{property.Name}' has",
            _ => null,
        };
    }

    private static bool HasType(IPropertySymbol property, ITypeSymbol type)
    {
        return SymbolEqualityComparer.Default.Equals(Symbols.WithoutNullability(property.Type, out _), Symbols.WithoutNullability(type, out _));
    }
}
