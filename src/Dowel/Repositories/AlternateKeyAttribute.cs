namespace Dowel;

/// <summary>
/// On a generated repository, names the entity property that holds a key from another system. The alternate key
/// actions look rows up by it.
/// </summary>
/// <param name="property">The entity property, passed with <see langword="nameof"/>.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class AlternateKeyAttribute(string property) : Attribute
{
    /// <summary>The entity property that holds the alternate key.</summary>
    public string Property { get; } = property;
}
