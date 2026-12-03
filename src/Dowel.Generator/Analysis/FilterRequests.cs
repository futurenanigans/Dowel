using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// The filter types whose helpers are generated: the ones a generated filtered action takes, and the ones the
// repository asks for with [GenerateFilter] for its own methods. An attribute that names no type is reported on itself.
internal static class FilterRequests
{
    public static EquatableArray<FilterModel> Read(IEnumerable<INamedTypeSymbol> generated, INamedTypeSymbol contract, RepositoryScope scope)
    {
        IEnumerable<ITypeSymbol> taken = generated.Select(StorageActions.FilterOf).OfType<ITypeSymbol>();
        return FilterAnalyzer.ReadAll(taken.Concat(Requested(scope)), contract, scope);
    }

    private static IEnumerable<ITypeSymbol> Requested(RepositoryScope scope)
    {
        foreach (AttributeData attribute in Symbols.Attributes(scope.Repository, KnownTypes.GenerateFilterAttribute))
        {
            if (attribute.ConstructorArguments is [{ Value: ITypeSymbol filter }])
            {
                yield return filter;
                continue;
            }

            scope.Diagnostics.Add(attribute, Diagnostics.MappingTargetNotFound, KnownTypes.GenerateFilterName, Symbols.Named(scope.Repository), "null", "is not a filter type");
        }
    }
}
