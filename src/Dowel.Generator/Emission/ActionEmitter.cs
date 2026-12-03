using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes one generated action method. Every method is an explicit implementation, because two actions can share a
// signature, as delete by id and delete by alternate key do when both keys are ints. The reads are written here and
// query the stored rows only; WriteActionEmitter writes the actions that change rows.
internal static class ActionEmitter
{
    public static void Emit(ActionScope scope)
    {
        CodeWriter writer = scope.Writer;
        ActionModel action = scope.Action;
        string page = $"{GlobalNames.Task}<{GlobalNames.PagedResult}<{scope.Model.ContractType}>>";
        switch (action.Kind)
        {
            case ActionKind.GetById:
                EmitGet(scope, ActionFragments.IdArgument, ActionFragments.ByKey(scope.Model));
                break;

            case ActionKind.GetByAlternateKey:
                EmitGet(scope, EqualityEmitter.KeyArgument, ActionFragments.ByAlternateKey(scope.Model));
                break;

            case ActionKind.GetByIds:
                EmitGetByIds(scope);
                break;

            case ActionKind.ExistsById:
                writer.Open($"{GlobalNames.Task}<bool> {action.InterfaceType}.ExistsAsync({action.ArgumentType} {ActionFragments.IdArgument}, {ActionFragments.Token})");
                writer.Line($"return {GlobalNames.QueryableExtensions}.AnyAsync({ActionFragments.Set}, {ActionFragments.ByKey(scope.Model)}, cancellationToken);");
                break;

            case ActionKind.GetPage:
                writer.Open($"{page} {action.InterfaceType}.ListAsync(int page, int pageSize, {ActionFragments.Token})");
                EmitPageQuery(writer, $"{GlobalNames.Queryable}.OrderBy({ActionFragments.Untracked}, entity => entity.{ActionFragments.Key(scope.Model)})", "page", "pageSize");
                break;

            case ActionKind.GetFilteredPage or ActionKind.CountFiltered:
                EmitFiltered(scope, page, PagingEmitter.FilterPage(scope.Model, action.ArgumentType, "filter"));
                break;

            default:
                WriteActionEmitter.Emit(scope);
                break;
        }

        writer.Close();
    }

    private static void EmitGet(ActionScope scope, string argument, string predicate)
    {
        CodeWriter writer = scope.Writer;
        writer.Open($"{GlobalNames.Task}<{scope.Model.ContractType}?> {scope.Action.InterfaceType}.GetAsync({scope.Action.ArgumentType} {argument}, {ActionFragments.Token})");
        writer.Line($"return {GlobalNames.QueryableExtensions}.FirstOrDefaultAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Select(");
        writer.Line($"        {GlobalNames.Queryable}.Where(");
        writer.Line($"            {ActionFragments.Untracked},");
        writer.Line($"            {predicate}),");
        writer.Line(ActionFragments.LastProjectionArgument);
        writer.Line(ActionFragments.LastTokenArgument);
    }

    // The keys are copied into a List, whose Contains every supported EF Core version translates to IN.
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.GeneratedLookupTests.RowsAreReadByTheirKeysInKeyOrderWithMissingAndRepeatedKeysLeftOut"}
    private static void EmitGetByIds(ActionScope scope)
    {
        CodeWriter writer = scope.Writer;
        ActionModel action = scope.Action;
        string keys = $"{GlobalNames.List}<{action.ArgumentType}>";
        writer.Open($"async {GlobalNames.Task}<{GlobalNames.IReadOnlyList}<{scope.Model.ContractType}>> {action.InterfaceType}.GetAsync({GlobalNames.IReadOnlyCollection}<{action.ArgumentType}> ids, {ActionFragments.Token})");
        writer.Line($"{GlobalNames.ArgumentNullException}.ThrowIfNull(ids);");
        writer.Line($"{keys} keys = new {keys}(ids);");
        writer.Line($"return await {GlobalNames.QueryableExtensions}.ToListAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Select(");
        writer.Line($"        {GlobalNames.Queryable}.OrderBy(");
        writer.Line($"            {GlobalNames.Queryable}.Where(");
        writer.Line($"                {ActionFragments.Untracked},");
        writer.Line($"                entity => keys.Contains(entity.{ActionFragments.Key(scope.Model)})),");
        writer.Line($"            entity => entity.{ActionFragments.Key(scope.Model)}),");
        writer.Line(ActionFragments.LastProjectionArgument);
        writer.Line(ActionFragments.LastTokenArgument);
    }

    private static void EmitFiltered(ActionScope scope, string page, (string Page, string PageSize) read)
    {
        CodeWriter writer = scope.Writer;
        ActionModel action = scope.Action;
        if (action.Kind == ActionKind.CountFiltered)
        {
            writer.Open($"{GlobalNames.Task}<int> {action.InterfaceType}.CountAsync({action.ArgumentType} filter, {ActionFragments.Token})");
            writer.Line($"return {GlobalNames.QueryableExtensions}.CountAsync(ApplyFilter({ActionFragments.Set}, filter), cancellationToken);");
            return;
        }

        writer.Open($"{page} {action.InterfaceType}.ListAsync({action.ArgumentType} filter, {ActionFragments.Token})");
        EmitPageQuery(writer, $"ApplySort(ApplyFilter({ActionFragments.Untracked}, filter), filter)", read.Page, read.PageSize);
    }

    private static void EmitPageQuery(CodeWriter writer, string ordered, string page, string pageSize)
    {
        writer.Line("return ToPageAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Select(");
        writer.Line($"        {ordered},");
        writer.Line(ActionFragments.LastProjectionArgument);
        writer.Line($"    {page},");
        writer.Line($"    {pageSize},");
        writer.Line(ActionFragments.LastTokenArgument);
    }
}
