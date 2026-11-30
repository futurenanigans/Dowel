using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes ApplySort for one filter type: a switch on the sort's column that orders by the path its enum member names,
// then by primary key ascending, so rows with equal values keep one order from page to page. An unset sort, or a
// filter type without one, orders by primary key alone. A column or direction outside its enum's members is refused.
internal static class SortEmitter
{
    private const string Row = "entity";

    public static void EmitApplySort(CodeWriter writer, RepositoryModel model, FilterModel filter)
    {
        string byKey = $"{Row} => {Row}.{Identifiers.Escape(model.KeyProperty)}";
        string ordered = $"{GlobalNames.IOrderedQueryable}<{model.EntityType}>";
        writer.Open($"private static {ordered} ApplySort({GlobalNames.IQueryable}<{model.EntityType}> query, {filter.FilterType} filter)");
        if (filter.Sort is not { } sort)
        {
            writer.Line($"return {GlobalNames.Queryable}.OrderBy(query, {byKey});");
            writer.Close();
            return;
        }

        string outOfRange = $"throw new {GlobalNames.ArgumentOutOfRangeException}(nameof(filter)";
        writer.Line($"{GlobalNames.ArgumentNullException}.ThrowIfNull(filter);");
        writer.Open($"if (!filter.{Identifiers.Escape(sort.Property)}.HasValue)");
        writer.Line($"return {GlobalNames.Queryable}.OrderBy(query, {byKey});");
        writer.Close();
        writer.Line();
        writer.Line($"{GlobalNames.SortOrder}<{sort.ColumnType}> sort = filter.{Identifiers.Escape(sort.Property)}.Value;");
        writer.Line(
            $"bool descending = sort.Direction switch {{ {GlobalNames.SortDirection}.Ascending => false, {GlobalNames.SortDirection}.Descending => true, "
            + $"_ => {outOfRange}, sort.Direction, \"{sort.Property} has a direction that is not a SortDirection member.\") }};");
        writer.Line($"{ordered} sorted;");
        writer.Open("switch (sort.Column)");
        foreach (SortKey key in sort.Keys)
        {
            string by = $"{Row} => {Row}.{key.Path}";
            writer.Line($"case {sort.ColumnType}.{Identifiers.Escape(key.Member)}:");
            writer.Line($"    sorted = descending ? {GlobalNames.Queryable}.OrderByDescending(query, {by}) : {GlobalNames.Queryable}.OrderBy(query, {by});");
            writer.Line("    break;");
        }

        writer.Line("default:");
        writer.Line($"    {outOfRange}, sort.Column, \"{sort.Property} has a column that is not a member of its enum.\");");
        writer.Close();
        writer.Line();
        writer.Line($"return {GlobalNames.Queryable}.ThenBy(sorted, {byKey});");
        writer.Close();
    }
}
