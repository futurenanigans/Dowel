using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// The Dowel types a filter property is recognised by, looked up once for the compilation. A type the compilation does
// not reference is null, and no property matches it. The IPagedRequest members a filter type implements are its page,
// not conditions.
internal sealed record FilterTypes(INamedTypeSymbol? Optional, INamedTypeSymbol? SortOrder, INamedTypeSymbol? ValueRange, INamedTypeSymbol? PagedRequest)
{
    public static FilterTypes Read(Compilation compilation)
    {
        return new FilterTypes(
            compilation.GetTypeByMetadataName(KnownTypes.Optional),
            compilation.GetTypeByMetadataName(KnownTypes.SortOrder),
            compilation.GetTypeByMetadataName(KnownTypes.ValueRange),
            compilation.GetTypeByMetadataName(KnownTypes.PagedRequest));
    }

    public HashSet<IPropertySymbol> PageMembers(ITypeSymbol filter)
    {
        HashSet<IPropertySymbol> members = new(SymbolEqualityComparer.Default);
        if (PagedRequest is { } pagedRequest && filter.AllInterfaces.Contains(pagedRequest, SymbolEqualityComparer.Default))
        {
            members.UnionWith(pagedRequest.GetMembers()
                .Select(member => filter.TypeKind == TypeKind.Interface ? member : filter.FindImplementationForInterfaceMember(member))
                .OfType<IPropertySymbol>());
        }

        return members;
    }
}
