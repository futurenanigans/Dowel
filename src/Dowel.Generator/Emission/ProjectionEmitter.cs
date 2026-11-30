using System.Linq;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the Projection property: the contract's constructor call and object initializer, a nested contract for each
// navigation member, and Enumerable.Select over each collection navigation. Each Select lambda's parameter is numbered
// by its depth, so a nested lambda never shadows the one around it. An insert returns the compiled projection of the
// entity it saved only when the projection reads no navigation, which that entity does not have loaded.
internal static class ProjectionEmitter
{
    private const string Row = "entity";

    private const string Separator = ", ";

    public static void Emit(CodeWriter writer, RepositoryModel model, ProjectionModel projection)
    {
        string function = $"{GlobalNames.Func}<{model.EntityType}, {model.ContractType}>";
        writer.Line($"internal static {GlobalNames.Expression}<{function}> Projection {{ get; }} =");
        writer.Line($"    {Row} => {Construct(projection.Contract, Row, 0)};");
        if (!projection.ReadsNavigations && model.Actions.Any(action => action.Kind == ActionKind.Add))
        {
            writer.Separate();
            writer.Line($"private static readonly {function} s_toContract = Projection.Compile();");
        }
    }

    private static string Construct(ContractProjection contract, string row, int depth)
    {
        string call = $"new {contract.ContractType}({string.Join(Separator, contract.Arguments.Select(value => Value(value, row, depth)))})";
        if (contract.Initializers.Count == 0)
        {
            return call;
        }

        string initializers = string.Join(Separator, contract.Initializers.Select(member => $"{Identifiers.Escape(member.Name)} = {Value(member.Value, row, depth)}"));
        return $"{call} {{ {initializers} }}";
    }

    private static string Value(ProjectedValue value, string row, int depth)
    {
        string read = $"{row}.{value.Path}";
        return value.Nested switch
        {
            null => read,
            { } nested when value.Kind == ProjectedValueKind.Single => Construct(nested, read, depth),
            { } nested when value.Kind == ProjectedValueKind.OptionalSingle => $"({read} == null ? null : {Construct(nested, read, depth)})",
            { } nested => Collection(value.Kind, read, nested, depth + 1),
        };
    }

    private static string Collection(ProjectedValueKind kind, string read, ContractProjection element, int depth)
    {
        string parameter = $"item{depth}";
        string select = $"{GlobalNames.Enumerable}.Select({read}, {parameter} => {Construct(element, parameter, depth)})";
        string materialize = kind == ProjectedValueKind.List ? "ToList" : "ToArray";
        return $"{GlobalNames.Enumerable}.{materialize}({select})";
    }
}
