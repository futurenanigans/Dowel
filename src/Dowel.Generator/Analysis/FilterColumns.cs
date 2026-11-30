using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

// Finds the column a filter condition or a sort key names. A name matches a contract member, a constructor parameter
// or an initialized property, without case as the projection does, and goes to that member's column or [MapColumn]
// path. A name no contract member has goes to the entity property of that name.
internal sealed class FilterColumns
{
    private readonly ColumnMaps _maps;
    private readonly string[] _members;

    public FilterColumns(INamedTypeSymbol contract, RepositoryScope scope)
    {
        _maps = scope.Columns;
        Contract = contract;
        Entity = scope.Entity;
        ContractTarget? target = ContractMembers.Read(contract, out _);
        _members = target is null
            ? []
            : [.. target.Parameters.Select(parameter => parameter.Name).Concat(target.Initialized.Select(property => property.Name))];
    }

    public INamedTypeSymbol Contract { get; }

    public ITypeSymbol Entity { get; }

    public ColumnPath? Find(string name)
    {
        string? member = _members.FirstOrDefault(candidate => string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase));
        string column = member is null ? name : _maps.MappedColumn(member);
        return Navigations.Resolve(Entity, column, out _);
    }

    public static bool CanBeNull(ColumnPath column)
    {
        ITypeSymbol type = column.Leaf.Type;
        Symbols.WithoutNullability(type, out bool nullable);
        return nullable || column.ThroughNullable || (type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.None);
    }
}
