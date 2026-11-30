using System.Linq;
using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

// Says whether a column's type can be compared with ==. A struct can when it declares a public == that takes the
// struct on both sides, which C# lifts for Nullable<T>; any other struct cannot, and the generated code calls Equals
// on it. Nullable<T> is read as its T, and the built-in types, enums and tuples have ==.
internal static class EqualityOperators
{
    public static bool AreMissingFrom(ITypeSymbol type)
    {
        ITypeSymbol compared = Symbols.WithoutNullability(type, out _);
        return compared is { IsValueType: true, SpecialType: SpecialType.None, TypeKind: not TypeKind.Enum, IsTupleType: false }
            && !compared.GetMembers(WellKnownMemberNames.EqualityOperatorName).Any(member => ComparesTwo(member, compared));
    }

    private static bool ComparesTwo(ISymbol member, ITypeSymbol compared)
    {
        return member is IMethodSymbol { DeclaredAccessibility: Accessibility.Public, Parameters: [{ } left, { } right] }
            && SymbolEqualityComparer.Default.Equals(left.Type, compared)
            && SymbolEqualityComparer.Default.Equals(right.Type, compared);
    }
}
