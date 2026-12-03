using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads [assembly: SetOnSave], which names the properties the DbContext sets when it saves. A declaration names a
// type and, optionally, some of its properties; with none it takes every property the type has. It applies to an
// entity that is the type, inherits it or implements it.
internal static class SavedColumns
{
    public static string[] Of(ITypeSymbol entity, Compilation compilation)
    {
        HashSet<string> saved = new(StringComparer.Ordinal);
        foreach (AttributeData attribute in Symbols.Attributes(compilation.Assembly, KnownTypes.SetOnSaveAttribute))
        {
            if (Declaration.Read(attribute) is { } declaration && declaration.AppliesTo(entity))
            {
                saved.UnionWith(declaration.Properties());
            }
        }

        return [.. Symbols.ReadableProperties(entity).Select(property => property.Name).Where(saved.Contains).OrderBy(name => name, StringComparer.Ordinal)];
    }

    public static EquatableArray<DiagnosticInfo> Check(ImmutableArray<AttributeData> attributes)
    {
        List<DiagnosticInfo> diagnostics = [];
        foreach (AttributeData attribute in attributes)
        {
            if (Declaration.Read(attribute) is not { } declaration)
            {
                continue;
            }

            foreach (string unknown in declaration.UnknownProperties())
            {
                string[] arguments = [KnownTypes.SetOnSaveName, Symbols.Named(declaration.Type), unknown, $"is not a property of '{Symbols.Named(declaration.Type)}'"];
                diagnostics.Add(new DiagnosticInfo(Diagnostics.MappingTargetNotFound, declaration.Location, new EquatableArray<string>([.. arguments])));
            }
        }

        return new EquatableArray<DiagnosticInfo>([.. diagnostics]);
    }

    private sealed record Declaration(INamedTypeSymbol Type, string[] Listed, LocationInfo? Location)
    {
        public static Declaration? Read(AttributeData attribute)
        {
            return attribute.ConstructorArguments is [{ Value: INamedTypeSymbol { TypeKind: not TypeKind.Error } type }, { } listed]
                ? new Declaration(type, [.. Symbols.Strings(listed)], LocationOf(attribute))
                : null;
        }

        public bool AppliesTo(ITypeSymbol entity)
        {
            for (ITypeSymbol? current = entity; current is not null; current = current.BaseType)
            {
                if (Is(current))
                {
                    return true;
                }
            }

            return entity.AllInterfaces.Any(Is);
        }

        public IEnumerable<string> Properties()
        {
            return Listed.Length == 0 ? Declared() : Listed;
        }

        public IEnumerable<string> UnknownProperties()
        {
            return Listed.Except(Declared(), StringComparer.Ordinal);
        }

        private static LocationInfo? LocationOf(AttributeData attribute)
        {
            return attribute.ApplicationSyntaxReference is { } reference
                ? LocationInfo.From(Microsoft.CodeAnalysis.Location.Create(reference.SyntaxTree, reference.Span))
                : null;
        }

        private IEnumerable<string> Declared()
        {
            return InheritedProperties.Read(Type).Properties.Select(property => property.Name);
        }

        private bool Is(ITypeSymbol candidate)
        {
            return SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, Type.OriginalDefinition);
        }
    }
}
