using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

// Says when the object initializer an insert builds its entity with cannot compile: the entity is abstract, has no
// constructor the repository can call without arguments, or has a C# required member the insert does not set. A
// constructor marked [SetsRequiredMembers] sets them itself, so the initializer owes it none.
internal static class EntityConstruction
{
    private const string SetsRequiredMembersAttribute = "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute";

    private const string Remedy = "implement the inserting action's method by hand";

    public static string[] RequiredMembers(RepositoryScope scope)
    {
        if (Constructor(scope) is not { } constructor || Symbols.Attributes(constructor, SetsRequiredMembersAttribute).Any())
        {
            return [];
        }

        return [.. Members(scope.Entity)
            .Where(member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })
            .Select(member => member.Name)
            .Distinct()];
    }

    public static string WhyNotSet(RepositoryScope scope, ITypeSymbol values, string member)
    {
        return $"an insert of '{Symbols.Named(values)}' does not set required member '{Symbols.Named(scope.Entity)}.{member}'; write it from '{Symbols.Named(values)}', or {Remedy}";
    }

    public static string? WhyNotConstructible(RepositoryScope scope)
    {
        if (scope.Entity.IsAbstract)
        {
            return $"'{Symbols.Named(scope.Entity)}' is abstract, and an insert constructs it; {Remedy}";
        }

        return Constructor(scope) is null
            ? $"'{Symbols.Named(scope.Entity)}' has no parameterless constructor '{Symbols.Named(scope.Repository)}' can call, and an insert constructs it with one; {Remedy}"
            : null;
    }

    private static IMethodSymbol? Constructor(RepositoryScope scope)
    {
        return scope.Entity is INamedTypeSymbol { IsAbstract: false } entity
            ? entity.InstanceConstructors
                .Where(constructor => constructor.Parameters.All(parameter => parameter.IsOptional || parameter.IsParams))
                .Where(constructor => scope.Compilation.IsSymbolAccessibleWithin(constructor, scope.Repository))
                .OrderBy(constructor => constructor.Parameters.Length)
                .FirstOrDefault()
            : null;
    }

    private static IEnumerable<ISymbol> Members(ITypeSymbol type)
    {
        for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            foreach (ISymbol member in current.GetMembers())
            {
                yield return member;
            }
        }
    }
}
