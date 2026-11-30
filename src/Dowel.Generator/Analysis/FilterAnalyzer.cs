using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads each filter type a generated filtered action takes. Every readable property other than the IPagedRequest
// members is a condition or the sort, and its type decides which: Optional<SortOrder<TColumn>> is the sort, and any
// other Optional<T> is a condition. A property of any other type is an error, so a value set on the filter is never
// silently ignored. An interface filter type is read with the properties of its base interfaces, each name once, and
// a name it inherits from two unrelated interfaces is an error.
internal sealed class FilterAnalyzer
{
    private readonly FilterColumns _columns;
    private readonly FilterReport _report;
    private readonly FilterConditions _conditions;
    private readonly FilterTypes _types;

    private FilterAnalyzer(FilterColumns columns, FilterReport report, FilterTypes types)
    {
        _columns = columns;
        _report = report;
        _conditions = new FilterConditions(columns, report, types);
        _types = types;
    }

    public static EquatableArray<FilterModel> ReadAll(IEnumerable<ITypeSymbol> filterTypes, INamedTypeSymbol contract, RepositoryScope scope)
    {
        ITypeSymbol[] filters = [.. filterTypes.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)];
        if (filters.Length == 0)
        {
            return default;
        }

        FilterColumns columns = new(contract, scope);
        FilterAnalyzer analyzer = new(columns, new FilterReport(scope.Diagnostics), FilterTypes.Read(scope.Compilation));
        return new EquatableArray<FilterModel>([.. filters.Select(analyzer.Read)]);
    }

    private FilterModel Read(ITypeSymbol filter)
    {
        HashSet<IPropertySymbol> pageMembers = _types.PageMembers(filter);
        InheritedProperties properties = InheritedProperties.Read(filter);
        _report.Ambiguous(filter, properties);

        List<FilterCondition> conditions = [];
        FilterSort? sort = null;
        bool declaresCondition = false;
        foreach (IPropertySymbol property in properties.Properties.Where(property => !pageMembers.Contains(property)))
        {
            FilterProperty source = new(filter, property);
            if (Symbols.ArgumentOf(property.Type, _types.Optional) is not { } value)
            {
                _report.NotACondition(source);
            }
            else if (Symbols.ArgumentOf(value, _types.SortOrder) is INamedTypeSymbol { TypeKind: TypeKind.Enum } columns)
            {
                if (sort is null)
                {
                    sort = FilterSorts.Read(source, columns, _columns, _report);
                }
                else
                {
                    _report.SecondSort(source);
                }
            }
            else
            {
                declaresCondition = true;
                if (_conditions.Read(source, value) is { } condition)
                {
                    conditions.Add(condition);
                }
            }
        }

        if (!declaresCondition && sort is null && !properties.HasAmbiguous)
        {
            _report.WithoutCondition(filter);
        }

        return new FilterModel(Symbols.QualifiedWithoutAnnotation(filter), new EquatableArray<FilterCondition>([.. conditions]), sort, ReadByName(properties, pageMembers));
    }

    private static EquatableArray<string> ReadByName(InheritedProperties properties, HashSet<IPropertySymbol> pageMembers)
    {
        return new EquatableArray<string>([.. properties.Properties
            .Where(pageMembers.Contains)
            .Select(property => property.Name)]);
    }
}
