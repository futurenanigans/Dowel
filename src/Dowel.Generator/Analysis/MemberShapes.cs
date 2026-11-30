using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Decides from types alone how one contract member is read from the column it was matched to: as the column itself,
// as a nested contract built from a navigation to one row, or as a list or array of them built from a collection
// navigation. Reading the nested contract and reporting the decision are the caller's.
internal static class MemberShapes
{
    public static MemberShape Classify(Compilation compilation, ITypeSymbol member, ColumnPath column)
    {
        ITypeSymbol columnType = column.Leaf.Type;
        if (compilation.ClassifyConversion(columnType, member).IsImplicit)
        {
            return ClassifyColumn(member, column);
        }

        if (Navigations.CollectionElement(columnType) is { } element && Symbols.ElementType(member) is INamedTypeSymbol elementContract && Navigations.IsContract(elementContract))
        {
            return ClassifyCollection(compilation, member, element, elementContract);
        }

        if (Navigations.IsSingle(columnType) && member is INamedTypeSymbol contract && Navigations.IsContract(contract))
        {
            return ClassifySingle(member, column, contract);
        }

        return MemberShape.DoesNotConvert(string.Empty);
    }

    private static MemberShape ClassifyColumn(ITypeSymbol member, ColumnPath column)
    {
        ITypeSymbol columnType = column.Leaf.Type;
        if (column.ThroughNullable && member.IsValueType && member.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T)
        {
            return MemberShape.DoesNotConvert("; the path goes through a navigation that can be null");
        }

        bool dropsNull = columnType.IsReferenceType
            && (column.ThroughNullable || columnType.NullableAnnotation == NullableAnnotation.Annotated)
            && member.NullableAnnotation == NullableAnnotation.NotAnnotated
            && SymbolEqualityComparer.Default.Equals(columnType, member);
        return new MemberShape(ProjectedValueKind.Column, null, null, null, dropsNull);
    }

    private static MemberShape ClassifySingle(ITypeSymbol member, ColumnPath column, INamedTypeSymbol contract)
    {
        ITypeSymbol navigation = column.Leaf.Type;
        bool canBeNull = column.ThroughNullable || navigation.NullableAnnotation == NullableAnnotation.Annotated;
        if (canBeNull && member.NullableAnnotation == NullableAnnotation.NotAnnotated)
        {
            return MemberShape.DoesNotConvert("; the navigation can be null and the member cannot");
        }

        return MemberShape.Nested(canBeNull ? ProjectedValueKind.OptionalSingle : ProjectedValueKind.Single, contract, navigation);
    }

    private static MemberShape ClassifyCollection(Compilation compilation, ITypeSymbol member, ITypeSymbol element, INamedTypeSymbol contract)
    {
        INamedTypeSymbol? list = compilation.GetTypeByMetadataName(KnownTypes.List)?.Construct(contract);
        if (list is not null && compilation.ClassifyConversion(list, member).IsImplicit)
        {
            return MemberShape.Nested(ProjectedValueKind.List, contract, element);
        }

        return compilation.ClassifyConversion(compilation.CreateArrayTypeSymbol(contract), member).IsImplicit
            ? MemberShape.Nested(ProjectedValueKind.Array, contract, element)
            : MemberShape.DoesNotConvert($"; a collection navigation is read into a List<{contract.Name}> or an array");
    }
}

// Contract and Row are set for the nested kinds: the contract to build and the entity type it is built from.
// DoesNotConvert holds the end of the DWL003 message when the member cannot be read at all, and DropsNull is set when
// a nullable column is read into a member that is not.
internal sealed record MemberShape(ProjectedValueKind Kind, INamedTypeSymbol? Contract, ITypeSymbol? Row, string? DoesNotConvertReason, bool DropsNull)
{
    public static MemberShape DoesNotConvert(string reason)
    {
        return new MemberShape(ProjectedValueKind.Column, null, null, reason, DropsNull: false);
    }

    public static MemberShape Nested(ProjectedValueKind kind, INamedTypeSymbol contract, ITypeSymbol row)
    {
        return new MemberShape(kind, contract, row, null, DropsNull: false);
    }
}
