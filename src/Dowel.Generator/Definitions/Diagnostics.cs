using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Definitions;

internal static class Diagnostics
{
    private const string Category = "Dowel";

    public static readonly DiagnosticDescriptor CannotGenerate = Error(
        "DWL001",
        "Repository cannot be generated",
        "'{0}' cannot be generated: {1}");

    public static readonly DiagnosticDescriptor ContractParameterWithoutColumn = Error(
        "DWL002",
        "Contract member has no column",
        "Member '{0}' of '{1}' reads '{2}', and '{3}' has no readable property of that name; name the column with [MapColumn] on the repository");

    public static readonly DiagnosticDescriptor ColumnDoesNotConvert = Error(
        "DWL003",
        "Column does not convert to the contract member",
        "Column '{0}' holds '{1}', which does not convert to member '{2}' of type '{3}'{4}");

    public static readonly DiagnosticDescriptor WrittenValueWithoutColumn = Error(
        "DWL004",
        "Written value has no column",
        "'{0}.{1}' is written to '{2}', and '{3}' has no settable property of that name and a matching type; map it with [MapColumn], or implement the action's method by hand");

    public static readonly DiagnosticDescriptor FilterConditionWithoutColumn = Error(
        "DWL005",
        "Filter condition has no column",
        "'{0}.{1}' matches no member of '{2}' and no property of '{3}'; name it after a contract member or an entity property");

    public static readonly DiagnosticDescriptor FilterConditionTypeMismatch = Error(
        "DWL006",
        "Filter condition does not match its column's type",
        "'{0}.{1}' is '{2}', and column '{3}' holds '{4}'{5}");

    public static readonly DiagnosticDescriptor FilterPropertyNotACondition = Error(
        "DWL007",
        "Filter property is not a condition",
        "'{0}.{1}' is not a condition: make it Optional<T>, or move it out of the filter type, so that a value set on it is never ignored");

    public static readonly DiagnosticDescriptor MappingTargetNotFound = Error(
        "DWL008",
        "Mapping names a member that does not exist",
        "[{0}] on '{1}' names '{2}', which {3}");

    public static readonly DiagnosticDescriptor RequiredColumnNotWritten = Warning(
        "DWL009",
        "Insert leaves a required column at its default",
        "An insert of '{0}' leaves required column '{1}' at its default; add a property for it to '{0}', list it in [NotWritten] on the repository when the database fills it, or name it in [assembly: SetOnSave] when the context sets it on save");

    public static readonly DiagnosticDescriptor NullableColumnIntoNonNullableMember = Warning(
        "DWL010",
        "Nullable column is read into a non-nullable member",
        "Column '{0}' can be null, and member '{1}' of type '{2}' cannot");

    public static readonly DiagnosticDescriptor OptionalValueInInsert = Error(
        "DWL011",
        "Inserted values type has an Optional property",
        "'{0}.{1}' is an Optional, and '{0}' is inserted, which writes every column; an Optional property belongs in a values type that only IUpdateById takes");

    public static readonly DiagnosticDescriptor FilterSortCannotBeGenerated = Error(
        "DWL012",
        "Filter sort cannot be generated",
        "The sort of '{0}' cannot be generated: {1}");

    public static readonly DiagnosticDescriptor FilterWithoutCondition = Warning(
        "DWL013",
        "Filter has no condition",
        "'{0}' has no Optional condition and no sort, so it matches every row in primary key order");

    public static readonly DiagnosticDescriptor RangeOfUnorderedType = Error(
        "DWL014",
        "Range filter on a type without an order",
        "'{0}.{1}' is a range of '{2}', which has no order a query can compare; a range takes a number, char, a date or time type, or an enum");

    public static readonly DiagnosticDescriptor ReservedMemberName = Error(
        "DWL015",
        "Member name is reserved for generated code",
        "'{0}.{1}' has a name the generated half of the class declares; rename it");

    public static readonly DiagnosticDescriptor AmbiguousInheritedProperty = Error(
        "DWL016",
        "Property is inherited from two interfaces",
        "'{0}' inherits '{1}' from both '{2}' and '{3}', so '{1}' cannot be read through '{0}'; redeclare '{1}' on '{0}' with the new modifier");

    public static readonly DiagnosticDescriptor NullableValueIntoNonNullableColumn = Warning(
        "DWL017",
        "Nullable value is written to a column that cannot be null",
        "'{0}.{1}' can be null, and column '{2}' of type '{3}' cannot");

    private static DiagnosticDescriptor Error(string id, string title, string message)
    {
        return new DiagnosticDescriptor(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
    }

    private static DiagnosticDescriptor Warning(string id, string title, string message)
    {
        return new DiagnosticDescriptor(id, title, message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true);
    }
}
