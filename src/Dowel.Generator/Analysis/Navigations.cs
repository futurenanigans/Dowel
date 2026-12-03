using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// How the entity reaches other rows. A navigation is a property whose type is a class other than string, a collection
// navigation is one whose type enumerates such a class, and a column path is a dotted chain of navigations to one row
// that ends in any readable property.
internal static class Navigations
{
    public static bool IsSingle(ITypeSymbol type)
    {
        return type.TypeKind == TypeKind.Class && type.SpecialType != SpecialType.System_String && CollectionElement(type) is null;
    }

    public static ITypeSymbol? CollectionElement(ITypeSymbol type)
    {
        return Symbols.ElementType(type) is { TypeKind: TypeKind.Class, SpecialType: not SpecialType.System_String } element ? element : null;
    }

    public static bool IsContract(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { TypeKind: TypeKind.Class, SpecialType: SpecialType.None } && !Symbols.IsInSystemNamespace(type);
    }

    public static bool IsPath(string column)
    {
        return column.IndexOf(ProjectedValue.PathSeparator) >= 0;
    }

    public static ColumnPath? Resolve(ITypeSymbol source, string path, out string failure)
    {
        List<string> names = [];
        StringBuilder expression = new();
        bool throughNullable = false;
        IPropertySymbol? leaf = null;
        foreach (string segment in path.Split(ProjectedValue.PathSeparator))
        {
            if (leaf is not null && !IsSingle(leaf.Type))
            {
                failure = $"goes through '{leaf.Name}', which is not a navigation to one row";
                return null;
            }

            ITypeSymbol owner = leaf?.Type ?? source;
            IPropertySymbol? property = Symbols.ReadableProperties(owner).FirstOrDefault(candidate => string.Equals(candidate.Name, segment, StringComparison.OrdinalIgnoreCase));
            if (property is null)
            {
                failure = $"has no segment '{segment}' on '{Symbols.Named(owner)}'";
                return null;
            }

            if (leaf is not null)
            {
                bool nullable = ColumnPath.IsAnnotated(leaf);
                throughNullable |= nullable;
                expression.Append(nullable ? ColumnPath.NullForgiving : string.Empty).Append(ProjectedValue.PathSeparator);
            }

            names.Add(property.Name);
            expression.Append(Identifiers.Escape(property.Name));
            leaf = property;
        }

        failure = string.Empty;
        return leaf is null ? null : new ColumnPath(string.Join(ProjectedValue.PathSeparator.ToString(), names), expression.ToString(), leaf, throughNullable);
    }
}

// A column the projection reads: the property path from the row as messages name it, the same path as the C#
// expression the generated code reads, the property it ends in, and whether a navigation on the way can be null.
internal sealed record ColumnPath(string Path, string Expression, IPropertySymbol Leaf, bool ThroughNullable)
{
    public const string NullForgiving = "!";

    public ProjectedValue Read(MemberShape shape, ContractProjection? nested)
    {
        bool forgivesLeaf = IsAnnotated(Leaf) && (shape.DropsNull || shape.Kind is ProjectedValueKind.List or ProjectedValueKind.Array);
        return new ProjectedValue(shape.Kind, forgivesLeaf ? Expression + NullForgiving : Expression, nested);
    }

    public static bool IsAnnotated(IPropertySymbol property)
    {
        return property.Type.NullableAnnotation == NullableAnnotation.Annotated;
    }
}
