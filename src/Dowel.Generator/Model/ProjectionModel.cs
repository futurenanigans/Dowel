namespace Dowel.Generator.Model;

internal enum ProjectedValueKind
{
    Column,
    Single,
    OptionalSingle,
    List,
    Array,
}

// How the entity becomes the contract. ReadsNavigations is set when a member reads through a navigation, which an
// entity that an insert has just saved does not have loaded.
internal sealed record ProjectionModel(ContractProjection Contract, bool ReadsNavigations);

internal sealed record ContractProjection(string ContractType, EquatableArray<ProjectedValue> Arguments, EquatableArray<ProjectedMember> Initializers);

internal sealed record ProjectedMember(string Name, ProjectedValue Value);

// Path is the property or dotted path read from the row being projected, written as the C# expression the generated
// code reads, so it carries the null-forgiving operator where a nullable read is taken as not null. Nested is the
// contract built from it for every kind but Column.
internal sealed record ProjectedValue(ProjectedValueKind Kind, string Path, ContractProjection? Nested)
{
    public bool ReadsNavigation => Nested is not null || Path.IndexOf(PathSeparator) >= 0;

    public const char PathSeparator = '.';
}
