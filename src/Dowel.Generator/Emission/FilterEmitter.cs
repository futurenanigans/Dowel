using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the helpers for each filter type a generated action takes: ApplyFilter, which adds a Where for each condition
// that is set, and ApplySort when the entity has a key to order by. The filtered page and the count both call them,
// and so can a hand-written method of the class. Each set value is copied into a local first, so EF Core sends it as
// a parameter, and a set null is compared with ==, or with Equals for a struct column that declares no ==, so the
// query asks IS NULL. An any-of list is copied into a list of the column's type, which an empty list leaves matching
// no row and a null list refuses before any query.
internal static class FilterEmitter
{
    private const string Row = "entity";

    public static void EmitHelpers(CodeWriter writer, RepositoryModel model)
    {
        foreach (FilterModel filter in model.Filters)
        {
            writer.Separate();
            EmitApplyFilter(writer, model, filter);
            if (model.KeyProperty.Length > 0)
            {
                writer.Separate();
                SortEmitter.EmitApplySort(writer, model, filter);
            }
        }
    }

    private static void EmitApplyFilter(CodeWriter writer, RepositoryModel model, FilterModel filter)
    {
        string queryable = $"{GlobalNames.IQueryable}<{model.EntityType}>";
        writer.Open($"private static {queryable} ApplyFilter({queryable} query, {filter.FilterType} filter)");
        writer.Line($"{GlobalNames.ArgumentNullException}.ThrowIfNull(filter);");
        foreach (FilterCondition condition in filter.Conditions)
        {
            writer.Line();
            writer.Open($"if (filter.{Identifiers.Escape(condition.Property)}.HasValue)");
            EmitCondition(writer, condition);
            writer.Close();
        }

        writer.Line();
        writer.Line("return query;");
        writer.Close();
    }

    private static void EmitCondition(CodeWriter writer, FilterCondition condition)
    {
        string set = $"filter.{Identifiers.Escape(condition.Property)}.Value";
        string column = $"{Row}.{condition.Path}";
        switch (condition.Kind)
        {
            case ConditionKind.Equals:
                writer.Line($"{condition.ValueType} value = {set};");
                writer.Line(Where(EqualityEmitter.Compare(column, "value", condition.ColumnLacksEqualityOperator)));
                break;

            case ConditionKind.AnyOf:
                writer.Line($"{GlobalNames.IEnumerable}<{condition.ValueType}>? values = {set};");
                writer.Open("if (values is null)");
                writer.Line($"throw new {GlobalNames.ArgumentException}(\"{condition.Property} is set to null; set it to the values to match, or leave it unset.\", nameof(filter));");
                writer.Close();
                writer.Line();
                writer.Line($"{GlobalNames.List}<{condition.ColumnType}> matches = new {GlobalNames.List}<{condition.ColumnType}>();");
                writer.Open($"foreach ({condition.ColumnType} item in values)");
                writer.Line("matches.Add(item);");
                writer.Close();
                writer.Line();
                writer.Line(Where($"matches.Contains({column})"));
                break;

            default:
                writer.Line($"{GlobalNames.ValueRange}<{condition.ValueType}> range = {set};");
                writer.Open("if (range.Min is { } min)");
                writer.Line(Where($"{column} >= min"));
                writer.Close();
                writer.Line();
                writer.Open("if (range.Max is { } max)");
                writer.Line(Where($"{column} <= max"));
                writer.Close();
                break;
        }
    }

    private static string Where(string predicate)
    {
        return $"query = {GlobalNames.Queryable}.Where(query, {Row} => {predicate});";
    }
}
