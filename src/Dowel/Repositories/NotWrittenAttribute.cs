namespace Dowel;

/// <summary>
/// On a generated repository, names entity properties that an insert leaves at their default on purpose, such as a
/// column the database fills with a default value. A required column that no property of an inserted values type
/// writes is otherwise reported as warning DWL009.
/// </summary>
/// <param name="properties">The entity properties, each passed with <see langword="nameof"/>.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class NotWrittenAttribute(params string[] properties) : Attribute
{
    /// <summary>The entity properties an insert does not write.</summary>
    public IReadOnlyList<string> Properties { get; } = properties;
}
