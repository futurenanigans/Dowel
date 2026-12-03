using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads the sort of a filter type: an Optional<SortOrder<TColumn>> property whose enum members each name a column the
// way a condition does. A member that names no column, or a navigation that has no order, is reported on the member,
// or on the property when the enum is not in source. Members that share a value are one key, as a switch sees them.
internal static class FilterSorts
{
    public static FilterSort Read(FilterProperty source, INamedTypeSymbol columns, FilterColumns resolver, FilterReport report)
    {
        List<SortKey> keys = [];
        HashSet<object> values = [];
        foreach (IFieldSymbol member in columns.GetMembers().OfType<IFieldSymbol>())
        {
            if (member.ConstantValue is not { } value)
            {
                continue;
            }

            ColumnPath? column = resolver.Find(member.Name);
            if (column is not null && IsSortable(column.Leaf.Type))
            {
                if (values.Add(value))
                {
                    keys.Add(new SortKey(member.Name, column.Expression));
                }

                continue;
            }

            string problem = column is null
                ? $"'{columns.Name}.{member.Name}' names no member of '{Symbols.Named(resolver.Contract)}' and no property of '{Symbols.Named(resolver.Entity)}'"
                : $"'{columns.Name}.{member.Name}' names '{column.Path}', which a query cannot sort by";
            ISymbol cause = member.Locations.Any(location => location.IsInSource) ? member : source.Property;
            report.SortKey(source.Filter, cause, problem);
        }

        return new FilterSort(source.Property.Name, Symbols.QualifiedWithoutAnnotation(columns), new EquatableArray<SortKey>([.. keys]));
    }

    private static bool IsSortable(ITypeSymbol type)
    {
        return !Navigations.IsSingle(type) && Symbols.ElementType(type) is null;
    }
}
