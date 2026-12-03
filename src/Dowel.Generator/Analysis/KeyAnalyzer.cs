using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// Finds the entity's primary key, the [AlternateKey] the repository names and the concurrency token. The primary key is
// the one the repository names with Key, then the one [PrimaryKey] or [Key] declares, then a property named Id or
// EntityNameId. The token is the one the repository names with Version, then the first property marked
// [ConcurrencyCheck] or [Timestamp]. KeyFit says which actions these keys cannot support.
internal static class KeyAnalyzer
{
    public static EntityKeys Read(INamedTypeSymbol repository, AttributeData attribute, ITypeSymbol entity, DiagnosticBag diagnostics)
    {
        IPropertySymbol[] properties = [.. Symbols.ReadableProperties(entity)];
        KeyScope scope = new(repository, entity, diagnostics);
        NamedProperty namedKey = ReadNamed(attribute, KnownTypes.KeyProperty, properties, scope);
        NamedProperty namedVersion = ReadNamed(attribute, KnownTypes.VersionProperty, properties, scope);
        string[] declared = namedKey.Property is { } keyProperty ? [keyProperty.Name] : DeclaredKey(entity, properties);
        IPropertySymbol? key = declared.Length switch
        {
            0 => ByName(properties, "Id") ?? ByName(properties, $"{entity.Name}Id"),
            1 => properties.FirstOrDefault(property => property.Name == declared[0]),
            _ => null,
        };

        AttributeData? alternate = Symbols.Attributes(repository, KnownTypes.AlternateKeyAttribute).FirstOrDefault();
        string? alternateName = alternate is { ConstructorArguments.Length: 1 } ? alternate.ConstructorArguments[0].Value as string : null;
        IPropertySymbol? alternateKey = properties.FirstOrDefault(property => property.Name == alternateName);
        if (alternate is not null && alternateName is not null && alternateKey is null)
        {
            diagnostics.Add(alternate, Diagnostics.MappingTargetNotFound, KnownTypes.AlternateKeyName, Symbols.Named(repository), alternateName, $"is not a property of '{Symbols.Named(entity)}'");
        }

        IPropertySymbol? version = namedVersion.IsNamed ? namedVersion.Property : properties.FirstOrDefault(IsConcurrencyToken);
        return new EntityKeys(entity, key, alternateKey, version, declared.Length > 1);
    }

    private static string[] DeclaredKey(ITypeSymbol entity, IPropertySymbol[] properties)
    {
        for (ITypeSymbol? current = entity; current is not null; current = current.BaseType)
        {
            if (Symbols.Attributes(current, KnownTypes.PrimaryKeyAttribute).FirstOrDefault() is { ConstructorArguments: [TypedConstant first, TypedConstant others] })
            {
                return [first.Value as string ?? string.Empty, .. Symbols.Strings(others)];
            }
        }

        return [.. properties.Where(property => Symbols.Attributes(property, KnownTypes.KeyAttribute).Any()).Select(property => property.Name)];
    }

    private static NamedProperty ReadNamed(AttributeData attribute, string argumentName, IPropertySymbol[] properties, KeyScope scope)
    {
        string? name = attribute.NamedArguments.FirstOrDefault(argument => argument.Key == argumentName).Value.Value as string;
        IPropertySymbol? property = properties.FirstOrDefault(candidate => candidate.Name == name);
        if (name is not null && property is null)
        {
            scope.Diagnostics.Add(attribute, Diagnostics.MappingTargetNotFound, KnownTypes.GeneratedRepositoryName, Symbols.Named(scope.Repository), name, $"is not a property of '{Symbols.Named(scope.Entity)}'");
        }

        return new NamedProperty(name is not null, property);
    }

    private static IPropertySymbol? ByName(IPropertySymbol[] properties, string name)
    {
        return properties.FirstOrDefault(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsConcurrencyToken(IPropertySymbol property)
    {
        return Symbols.Attributes(property, KnownTypes.ConcurrencyCheckAttribute).Any() || Symbols.Attributes(property, KnownTypes.TimestampAttribute).Any();
    }
}

// IsNamed is set when [GeneratedRepository] names the property, and Property is null when no property has that name.
internal sealed record NamedProperty(bool IsNamed, IPropertySymbol? Property);

internal sealed record KeyScope(INamedTypeSymbol Repository, ITypeSymbol Entity, DiagnosticBag Diagnostics);

internal sealed record EntityKeys(ITypeSymbol Entity, IPropertySymbol? Key, IPropertySymbol? AlternateKey, IPropertySymbol? Version, bool IsComposite)
{
    public bool AlternateKeyLacksEqualityOperator => AlternateKey is not null && EqualityOperators.AreMissingFrom(AlternateKey.Type);
}
