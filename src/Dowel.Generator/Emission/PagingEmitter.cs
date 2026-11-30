using System.Linq;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes ToPageAsync, which the generated paged actions and hand-written methods share, so a page is counted and
// sliced the same way everywhere. It refuses a page or page size below 1, and a page that starts after more rows than
// Skip takes, before querying, and reads the first page without Skip. It also writes how a filtered page reads its
// filter's page and page size: by name when the filter type exposes the member, and through IPagedRequest otherwise.
internal static class PagingEmitter
{
    public static (string Page, string PageSize) FilterPage(RepositoryModel model, string filterType, string filter)
    {
        FilterModel? taken = model.Filters.FirstOrDefault(candidate => candidate.FilterType == filterType);
        return (Member(taken, filter, "Page"), Member(taken, filter, "PageSize"));
    }

    public static void Emit(CodeWriter writer)
    {
        string result = $"{GlobalNames.PagedResult}<T>";
        string queryable = $"{GlobalNames.IQueryable}<T>";
        writer.Separate();
        writer.Open($"private static async {GlobalNames.Task}<{result}> ToPageAsync<T>({queryable} query, int page, int pageSize, {GlobalNames.CancellationToken} cancellationToken)");
        writer.Line($"{GlobalNames.ArgumentOutOfRangeException}.ThrowIfLessThan(page, 1);");
        writer.Line($"{GlobalNames.ArgumentOutOfRangeException}.ThrowIfLessThan(pageSize, 1);");
        writer.Line("long offset = (long)(page - 1) * pageSize;");
        writer.Open("if (offset > int.MaxValue)");
        writer.Line($"throw new {GlobalNames.ArgumentOutOfRangeException}(nameof(page), page, \"The page starts after more rows than a query can skip.\");");
        writer.Close();
        writer.Line();
        writer.Line($"int totalCount = await {GlobalNames.QueryableExtensions}.CountAsync(query, cancellationToken);");
        writer.Line($"{queryable} window = offset > 0 ? {GlobalNames.Queryable}.Skip(query, (int)offset) : query;");
        writer.Line($"{GlobalNames.List}<T> items = await {GlobalNames.QueryableExtensions}.ToListAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Take(window, pageSize),");
        writer.Line("    cancellationToken);");
        writer.Line();
        writer.Line($"return new {result}(items, page, pageSize, totalCount);");
        writer.Close();
    }

    private static string Member(FilterModel? taken, string filter, string member)
    {
        return taken is not null && taken.PageMembers.Contains(member)
            ? $"{filter}.{member}"
            : $"(({GlobalNames.IPagedRequest}){filter}).{member}";
    }
}
