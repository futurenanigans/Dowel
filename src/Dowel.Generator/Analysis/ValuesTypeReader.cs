using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads one values type into what a write of it sets: each property, an interface's inherited ones included, goes to
// the settable entity property of its name, or of the name [MapColumn] gives it. A dotted path is read-only, so a
// values property mapped to one is a diagnostic, and an Optional<T> property is matched by its T. A reference value
// that can be null, written to a column that cannot, is a warning on the property.
internal static class ValuesTypeReader
{
    public static WriteModel Read(ITypeSymbol values, bool assignedToExisting, RepositoryScope scope, OptionalValues optional)
    {
        InheritedProperties properties = InheritedProperties.Read(values);
        foreach (AmbiguousProperty ambiguous in properties.Ambiguous)
        {
            scope.Diagnostics.Add(values, Diagnostics.AmbiguousInheritedProperty, ambiguous.Arguments(values));
        }

        List<WrittenValue> written = [];
        bool hasPlainValue = false;
        foreach (IPropertySymbol value in properties.Properties)
        {
            ITypeSymbol? optionalValue = optional.ValueType(value.Type);
            string columnName = scope.Columns.MappedColumn(value.Name);
            IPropertySymbol? column = Navigations.IsPath(columnName)
                ? null
                : Symbols.ReadableProperties(scope.Entity).FirstOrDefault(candidate => candidate.Name == columnName);
            if (column is null || !CanSet(column, assignedToExisting, scope) || !scope.Compilation.ClassifyConversion(optionalValue ?? value.Type, column.Type).IsImplicit)
            {
                scope.Diagnostics.Add(value, Diagnostics.WrittenValueWithoutColumn, Symbols.Named(values), value.Name, columnName, Symbols.Named(scope.Entity));
                continue;
            }

            bool dropsNull = DropsNull(optionalValue ?? value.Type, column.Type);
            if (dropsNull)
            {
                scope.Diagnostics.Add(value, Diagnostics.NullableValueIntoNonNullableColumn, Symbols.Named(values), value.Name, column.Name, Symbols.Short(column.Type));
            }

            written.Add(new WrittenValue(value.Name, column.Name, optionalValue is not null, dropsNull));
            hasPlainValue |= optionalValue is null;
        }

        return new WriteModel(Symbols.QualifiedWithoutAnnotation(values), new EquatableArray<WrittenValue>([.. written]), hasPlainValue, Symbols.Named(values));
    }

    private static bool CanSet(IPropertySymbol column, bool assignedToExisting, RepositoryScope scope)
    {
        return column.SetMethod is { } setter
            && scope.Compilation.IsSymbolAccessibleWithin(setter, scope.Repository)
            && !(setter.IsInitOnly && assignedToExisting);
    }

    private static bool DropsNull(ITypeSymbol written, ITypeSymbol column)
    {
        return written is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.Annotated }
            && column is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.NotAnnotated };
    }
}
