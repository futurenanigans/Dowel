using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the expression an insert, an upsert or an update assigns to a column from the values argument: an Optional
// value through its Value, and a value that can be null, written to a column that cannot, with the null-forgiving
// operator, so the generated file carries no warning the caller cannot act on. The analysis warned on the property.
internal static class WrittenValueEmitter
{
    private const string OptionalValue = ".Value";

    private const string NullForgiving = "!";

    public static string Values(WrittenValue value)
    {
        return $"values.{Identifiers.Escape(value.Property)}";
    }

    public static string Read(WrittenValue value)
    {
        string read = value.IsOptional ? Values(value) + OptionalValue : Values(value);
        return value.DropsNull ? read + NullForgiving : read;
    }
}
