namespace Dowel;

/// <summary>
/// On a generated repository, names the entity property behind a member whose name differs from it. The contract
/// member of that name is read from the property, and a property of that name on a values type is written to it.
/// </summary>
/// <param name="contractMember">
/// The contract's constructor parameter or a property of a values type, passed with <see langword="nameof"/>.
/// </param>
/// <param name="column">The entity property, passed with <see langword="nameof"/>.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class MapColumnAttribute(string contractMember, string column) : Attribute
{
    /// <summary>The member of the contract or of a values type.</summary>
    public string ContractMember { get; } = contractMember;

    /// <summary>The entity property it is read from and written to.</summary>
    public string Column { get; } = column;
}
