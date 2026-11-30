namespace Dowel;

/// <summary>
/// Marks a partial class whose storage action interfaces are implemented at compile time for the given entity. The
/// class lists the actions itself or through an interface that inherits them, and takes the <c>DbContext</c> in its
/// primary constructor. An action method the class implements itself is left alone.
/// </summary>
/// <param name="entity">The EF Core entity type the repository stores.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GeneratedRepositoryAttribute(Type entity) : Attribute
{
    /// <summary>The EF Core entity type the repository stores.</summary>
    public Type Entity { get; } = entity;

    /// <summary>
    /// The entity property that is the primary key, passed with <see langword="nameof"/>. Set it when the key is
    /// configured only in <c>OnModelCreating</c>, which the generator cannot see. When it is not set, the key is the
    /// one <c>[PrimaryKey]</c> or <c>[Key]</c> names, or else the property named <c>Id</c> or after the type.
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// The entity property that is the concurrency token, passed with <see langword="nameof"/>. Set it when the token
    /// is configured only in <c>OnModelCreating</c>. When it is not set, the token is the property marked
    /// <c>[ConcurrencyCheck]</c> or <c>[Timestamp]</c>. The generated <c>VerifyModel</c> checks that the model treats
    /// it as a token.
    /// </summary>
    public string? Version { get; set; }
}
