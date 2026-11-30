namespace Dowel;

/// <summary>
/// On the assembly that holds the generated repositories, names entity properties the <c>DbContext</c> sets when it
/// saves, such as audit timestamps stamped in a <c>SaveChanges</c> override or an interceptor. An insert does not have
/// to write them: they are not reported as warning DWL009, and <c>VerifyModel</c> does not ask the model for a value.
/// </summary>
/// <param name="type">
/// The interface or base class the stamped entities share, or one entity type. The attribute applies to every entity
/// that is, implements or inherits it.
/// </param>
/// <param name="properties">
/// The properties of <paramref name="type"/> the context sets, each passed with <see langword="nameof"/>. When none
/// is given, every property <paramref name="type"/> has is taken.
/// </param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class SetOnSaveAttribute(Type type, params string[] properties) : Attribute
{
    /// <summary>The type whose properties the context sets.</summary>
    public Type Type { get; } = type;

    /// <summary>The properties the context sets, or none for every property of <see cref="Type"/>.</summary>
    public IReadOnlyList<string> Properties { get; } = properties;
}
