using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// The [MapColumn] overrides on a repository: where a contract member or a values property of a given name is read from
// or written to on the entity. A contract member may be mapped to a dotted path; a written value may not.
internal sealed class ColumnMaps
{
    private readonly Dictionary<string, (string Column, AttributeData Attribute)> _mapped = new(StringComparer.OrdinalIgnoreCase);

    public static ColumnMaps Read(INamedTypeSymbol repository)
    {
        ColumnMaps columns = new();
        foreach (AttributeData attribute in Symbols.Attributes(repository, KnownTypes.MapColumnAttribute))
        {
            if (Mapping(attribute) is { } mapping)
            {
                columns._mapped[mapping.Member] = (mapping.Column, attribute);
            }
        }

        return columns;
    }

    public string MappedColumn(string member)
    {
        return _mapped.TryGetValue(member, out (string Column, AttributeData Attribute) mapping) ? mapping.Column : member;
    }

    public AttributeData? MappingOf(string member)
    {
        return _mapped.TryGetValue(member, out (string Column, AttributeData Attribute) mapping) ? mapping.Attribute : null;
    }

    public void ReportUnused(RepositoryScope scope, INamedTypeSymbol contract, IEnumerable<INamedTypeSymbol> requested)
    {
        IEnumerable<ITypeSymbol> valuesTypes = requested.Select(StorageActions.ValuesOf).OfType<ITypeSymbol>();
        HashSet<string> members = new(StringComparer.OrdinalIgnoreCase);
        members.UnionWith(contract.InstanceConstructors.SelectMany(constructor => constructor.Parameters).Select(parameter => parameter.Name));
        members.UnionWith(Symbols.SettableProperties(contract).Select(property => property.Name));
        members.UnionWith(valuesTypes.SelectMany(values => InheritedProperties.Read(values).Properties).Select(property => property.Name));
        foreach (KeyValuePair<string, (string Column, AttributeData Attribute)> mapping in _mapped)
        {
            if (!members.Contains(mapping.Key))
            {
                scope.Diagnostics.Add(
                    mapping.Value.Attribute,
                    Diagnostics.MappingTargetNotFound,
                    KnownTypes.MapColumnName,
                    Symbols.Named(scope.Repository),
                    mapping.Key,
                    $"is not a constructor parameter or settable property of '{contract.Name}' or a property of a values type this repository writes");
            }
        }
    }

    private static (string Member, string Column)? Mapping(AttributeData attribute)
    {
        return attribute.ConstructorArguments is [{ Value: string member }, { Value: string column }] ? (member, column) : null;
    }
}
