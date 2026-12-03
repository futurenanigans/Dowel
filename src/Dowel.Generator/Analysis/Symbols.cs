using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

internal static class Symbols
{
    private static readonly SymbolDisplayFormat s_qualified = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static readonly SymbolDisplayFormat s_withContainingTypes = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static string Qualified(ITypeSymbol type)
    {
        return type.ToDisplayString(s_qualified);
    }

    // A contract or values type is constructed or matched by name, so a nullable annotation on the type argument that
    // names it must not reach the generated code. Pinned by
    // NullableAnnotationsOnTheContractAndValuesTypeArgumentsStillGenerateCode.
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.RepositoryGeneratorTests.NullableAnnotationsOnTheContractAndValuesTypeArgumentsStillGenerateCode"}
    public static string QualifiedWithoutAnnotation(ITypeSymbol type)
    {
        return Qualified(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
    }

    public static string Short(ITypeSymbol type)
    {
        return type.ToDisplayString(s_withContainingTypes);
    }

    public static string Named(ITypeSymbol type)
    {
        return Short(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
    }

    public static bool IsInSystemNamespace(ITypeSymbol type)
    {
        INamespaceSymbol? outermost = type.ContainingNamespace;
        while (outermost is { ContainingNamespace.IsGlobalNamespace: false })
        {
            outermost = outermost.ContainingNamespace;
        }

        return outermost is { IsGlobalNamespace: false, Name: nameof(System) };
    }

    public static IEnumerable<IPropertySymbol> SettableProperties(ITypeSymbol type)
    {
        return ReadableProperties(type).Where(property => property is
        {
            DeclaredAccessibility: Accessibility.Public,
            SetMethod.DeclaredAccessibility: Accessibility.Public,
        });
    }

    public static IEnumerable<IPropertySymbol> ReadableProperties(ITypeSymbol type)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (ITypeSymbol? current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        {
            foreach (IPropertySymbol property in current.GetMembers().OfType<IPropertySymbol>())
            {
                bool readable = property is { IsStatic: false, IsIndexer: false, GetMethod: not null }
                    && property.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;
                if (readable && seen.Add(property.Name))
                {
                    yield return property;
                }
            }
        }
    }

    public static ITypeSymbol WithoutNullability(ITypeSymbol type, out bool wasNullable)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            wasNullable = true;
            return nullable.TypeArguments[0];
        }

        wasNullable = type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated;
        return type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
    }

    public static ITypeSymbol? ElementType(ITypeSymbol type)
    {
        if (type.SpecialType == SpecialType.System_String)
        {
            return null;
        }

        IEnumerable<INamedTypeSymbol> candidates = type is INamedTypeSymbol named ? type.AllInterfaces.Prepend(named) : type.AllInterfaces;
        return candidates
            .FirstOrDefault(candidate => candidate.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            ?.TypeArguments[0];
    }

    public static ITypeSymbol? ArgumentOf(ITypeSymbol type, INamedTypeSymbol? definition)
    {
        return type is INamedTypeSymbol { IsGenericType: true } named && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, definition)
            ? named.TypeArguments[0]
            : null;
    }

    public static IEnumerable<AttributeData> Attributes(ISymbol symbol, string metadataName)
    {
        return symbol.GetAttributes().Where(attribute => attribute.AttributeClass?.ToDisplayString() == metadataName);
    }

    public static bool InheritsFrom(ITypeSymbol type, string metadataName)
    {
        for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == metadataName)
            {
                return true;
            }
        }

        return false;
    }

    public static IEnumerable<string> Strings(TypedConstant array)
    {
        return array.Kind == TypedConstantKind.Array ? array.Values.Select(value => value.Value).OfType<string>() : [];
    }
}
