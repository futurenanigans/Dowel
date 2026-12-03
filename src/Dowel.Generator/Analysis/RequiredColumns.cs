using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reports the required columns an insert leaves at their default. A required column is a settable public property of
// a scalar type (a value type, string or byte[]) that cannot be null, is mapped, is not filled in by the database or
// by EF Core's key convention, and is not the concurrency token. A column listed in [NotWritten] on the repository is
// left out, and so are one named by [assembly: SetOnSave] and the alternate key when only upserts insert the values type, since they set it from the key
// argument. A C# required member the initializer must set is left out too, because EntityConstruction reports it as
// an error. Navigations, owned types and collections are not checked.
internal static class RequiredColumns
{
    public static void Report(RepositoryScope scope, EntityKeys keys, IEnumerable<Insert> inserts, string[] requiredMembers)
    {
        HashSet<string> skipped = ReadNotWritten(scope);
        skipped.UnionWith(requiredMembers);
        skipped.UnionWith(scope.SetOnSave);
        IPropertySymbol[] required = [.. Symbols.SettableProperties(scope.Entity).Where(property => IsRequired(property, keys) && !skipped.Contains(property.Name))];
        foreach (Insert insert in inserts)
        {
            foreach (IPropertySymbol column in required.Where(column => !insert.Sets(column.Name, keys)))
            {
                scope.Diagnostics.Add(insert.Values, Diagnostics.RequiredColumnNotWritten, Symbols.Named(insert.Values), column.Name);
            }
        }
    }

    private static HashSet<string> ReadNotWritten(RepositoryScope scope)
    {
        HashSet<string> properties = new(Symbols.ReadableProperties(scope.Entity).Select(property => property.Name), StringComparer.Ordinal);
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (AttributeData attribute in Symbols.Attributes(scope.Repository, KnownTypes.NotWrittenAttribute))
        {
            IEnumerable<string> listed = attribute.ConstructorArguments is [{ } argument] ? Symbols.Strings(argument) : [];
            foreach (string name in listed)
            {
                if (properties.Contains(name))
                {
                    names.Add(name);
                    continue;
                }

                scope.Diagnostics.Add(
                    attribute,
                    Diagnostics.MappingTargetNotFound,
                    KnownTypes.NotWrittenName,
                    Symbols.Named(scope.Repository),
                    name,
                    $"is not a property of '{Symbols.Named(scope.Entity)}'");
            }
        }

        return names;
    }

    private static bool IsRequired(IPropertySymbol property, EntityKeys keys)
    {
        bool isToken = KeyAnalyzer.IsConcurrencyToken(property) || SymbolEqualityComparer.Default.Equals(property, keys.Version);
        if (!IsScalar(property.Type) || !CannotBeNull(property) || HasAttribute(property, KnownTypes.NotMappedAttribute) || isToken)
        {
            return false;
        }

        if (DatabaseGeneratedOption(property) is { } option)
        {
            return option == KnownTypes.DatabaseGeneratedOptionNone;
        }

        return !SymbolEqualityComparer.Default.Equals(property, keys.Key) || !IsGeneratedByKeyConvention(property.Type);
    }

    private static bool IsScalar(ITypeSymbol type)
    {
        return type.IsValueType
            || type.SpecialType == SpecialType.System_String
            || type is IArrayTypeSymbol { Rank: 1, ElementType.SpecialType: SpecialType.System_Byte };
    }

    private static bool CannotBeNull(IPropertySymbol property)
    {
        if (HasAttribute(property, KnownTypes.RequiredAttribute))
        {
            return true;
        }

        return property.Type.IsValueType
            ? property.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
            : property.Type.NullableAnnotation == NullableAnnotation.NotAnnotated;
    }

    private static int? DatabaseGeneratedOption(IPropertySymbol property)
    {
        return Symbols.Attributes(property, KnownTypes.DatabaseGeneratedAttribute).FirstOrDefault() is { ConstructorArguments: [{ Value: int option }] }
            ? option
            : null;
    }

    private static bool IsGeneratedByKeyConvention(ITypeSymbol type)
    {
        ITypeSymbol key = Symbols.WithoutNullability(type, out _);
        return key.SpecialType is SpecialType.System_Byte or SpecialType.System_SByte
                or SpecialType.System_Int16 or SpecialType.System_UInt16
                or SpecialType.System_Int32 or SpecialType.System_UInt32
                or SpecialType.System_Int64 or SpecialType.System_UInt64
            || key.ToDisplayString() == KnownTypes.Guid;
    }

    private static bool HasAttribute(IPropertySymbol property, string metadataName)
    {
        return Symbols.Attributes(property, metadataName).Any();
    }
}

internal sealed record Insert(ITypeSymbol Values, WriteModel Write, bool SetsAlternateKey)
{
    public bool Sets(string member, EntityKeys keys)
    {
        return Write.Values.Any(value => value.Column == member) || (SetsAlternateKey && keys.AlternateKey?.Name == member);
    }
}
