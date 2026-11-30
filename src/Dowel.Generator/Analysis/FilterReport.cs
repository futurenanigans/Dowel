using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// Reports what is wrong with a filter type on the symbol that causes it: the property, the enum member a sort key
// comes from, or the filter type itself. The message arguments are shaped here, so a check names only the cause.
internal sealed class FilterReport(DiagnosticBag diagnostics)
{
    private const string ShapeHint = "; a condition is Optional<T> of the column's type, Optional of a collection of it, or Optional<ValueRange<T>> of it";

    private const string NullHint = "; the column cannot be null, so a null value never matches";

    public void NotACondition(FilterProperty source)
    {
        Add(source.Property, Diagnostics.FilterPropertyNotACondition, source.Filter.Name, source.Property.Name);
    }

    public void WithoutColumn(FilterProperty source, FilterColumns columns)
    {
        Add(source.Property, Diagnostics.FilterConditionWithoutColumn, source.Filter.Name, source.Property.Name, columns.Contract.Name, columns.Entity.Name);
    }

    public void WrongShape(FilterProperty source, ColumnPath column)
    {
        Mismatch(source, column, ShapeHint);
    }

    public void NullNeverMatches(FilterProperty source, ColumnPath column)
    {
        Mismatch(source, column, NullHint);
    }

    public void Unordered(FilterProperty source, ITypeSymbol bound)
    {
        Add(source.Property, Diagnostics.RangeOfUnorderedType, source.Filter.Name, source.Property.Name, Symbols.Short(bound));
    }

    public void SecondSort(FilterProperty source)
    {
        string problem = $"'{source.Property.Name}' is a second sort, and a filter type has at most one";
        Add(source.Property, Diagnostics.FilterSortCannotBeGenerated, source.Filter.Name, problem);
    }

    public void SortKey(ITypeSymbol filter, ISymbol cause, string problem)
    {
        Add(cause, Diagnostics.FilterSortCannotBeGenerated, filter.Name, problem);
    }

    public void WithoutCondition(ITypeSymbol filter)
    {
        Add(filter, Diagnostics.FilterWithoutCondition, filter.Name);
    }

    public void Ambiguous(ITypeSymbol filter, InheritedProperties properties)
    {
        foreach (AmbiguousProperty property in properties.Ambiguous)
        {
            Add(filter, Diagnostics.AmbiguousInheritedProperty, property.Arguments(filter));
        }
    }

    private void Mismatch(FilterProperty source, ColumnPath column, string reason)
    {
        Add(
            source.Property,
            Diagnostics.FilterConditionTypeMismatch,
            source.Filter.Name,
            source.Property.Name,
            Symbols.Short(source.Property.Type),
            column.Path,
            Symbols.Short(column.Leaf.Type),
            reason);
    }

    private void Add(ISymbol cause, DiagnosticDescriptor descriptor, params string[] arguments)
    {
        diagnostics.Add(cause, descriptor, arguments);
    }
}

internal sealed record FilterProperty(ITypeSymbol Filter, IPropertySymbol Property);
