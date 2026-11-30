using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads one Optional<T> filter property into a condition on the column of its name. T decides the operator: the
// column's own type is equality, a collection of it is any-of, and ValueRange of it is a range, which needs a type a
// query can order. A nullable T on a column that cannot be null is refused, because the null it allows never matches.
internal sealed class FilterConditions(FilterColumns columns, FilterReport report, FilterTypes types)
{
    public FilterCondition? Read(FilterProperty source, ITypeSymbol value)
    {
        if (columns.Find(source.Property.Name) is not { } column)
        {
            report.WithoutColumn(source, columns);
            return null;
        }

        if (Symbols.ArgumentOf(value, types.ValueRange) is { } bound)
        {
            return ReadRange(source, bound, column);
        }

        if (Matches(value, column))
        {
            return Accept(source, new Operand(ConditionKind.Equals, value), column);
        }

        if (Symbols.ElementType(value) is { } element && Matches(element, column))
        {
            return Accept(source, new Operand(ConditionKind.AnyOf, element), column);
        }

        report.WrongShape(source, column);
        return null;
    }

    private FilterCondition? ReadRange(FilterProperty source, ITypeSymbol bound, ColumnPath column)
    {
        if (!IsOrdered(bound))
        {
            report.Unordered(source, bound);
            return null;
        }

        if (!Matches(bound, column))
        {
            report.WrongShape(source, column);
            return null;
        }

        return Condition(source, new Operand(ConditionKind.Range, bound), column);
    }

    private FilterCondition? Accept(FilterProperty source, Operand operand, ColumnPath column)
    {
        Symbols.WithoutNullability(operand.Type, out bool nullable);
        if (nullable && !FilterColumns.CanBeNull(column))
        {
            report.NullNeverMatches(source, column);
            return null;
        }

        return Condition(source, operand, column);
    }

    private static FilterCondition Condition(FilterProperty source, Operand operand, ColumnPath column)
    {
        return new FilterCondition(source.Property.Name, operand.Kind, column.Expression,Symbols.Qualified(operand.Type), Symbols.Qualified(column.Leaf.Type), EqualityOperators.AreMissingFrom(column.Leaf.Type));
    }

    private static bool Matches(ITypeSymbol value, ColumnPath column)
    {
        return SymbolEqualityComparer.Default.Equals(Symbols.WithoutNullability(value, out _), Symbols.WithoutNullability(column.Leaf.Type, out _));
    }

    private static bool IsOrdered(ITypeSymbol type)
    {
        return type.TypeKind == TypeKind.Enum
            || type.SpecialType is SpecialType.System_SByte or SpecialType.System_Byte
                or SpecialType.System_Int16 or SpecialType.System_UInt16
                or SpecialType.System_Int32 or SpecialType.System_UInt32
                or SpecialType.System_Int64 or SpecialType.System_UInt64
                or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal
                or SpecialType.System_Char or SpecialType.System_DateTime
            || type.ToDisplayString() is KnownTypes.DateTimeOffset or KnownTypes.DateOnly or KnownTypes.TimeOnly or KnownTypes.TimeSpan;
    }

    private sealed record Operand(ConditionKind Kind, ITypeSymbol Type);
}
