using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// Recognises a Dowel.Optional<T> property of a values type, which an update writes only when it is set, and reads its
// T, which is what is matched to the column.
internal sealed class OptionalValues(INamedTypeSymbol? optional)
{
    public static OptionalValues Read(Compilation compilation)
    {
        return new OptionalValues(compilation.GetTypeByMetadataName(KnownTypes.Optional));
    }

    public ITypeSymbol? ValueType(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { IsGenericType: true } named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, optional)
            ? named.TypeArguments[0]
            : null;
    }
}
