using System.Linq;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes one generated action method. Every method is an explicit implementation, because two actions can share a
// signature, as delete by id and delete by alternate key do when both keys are ints. Reads and lookups start from
// Rows(), so ShapeQuery applies to them; inserts and removals go to the DbSet. An insert whose projection reads
// through a navigation reads the saved row back, because the entity it saved has no navigation loaded. An upsert and
// a delete by alternate key look among the inserts the context has staged before they query: the upsert changes the
// staged row and keeps a row staged for deletion, and the delete takes the staged insert back out of the context.
internal static class ActionEmitter
{
    private const string Token = GlobalNames.CancellationToken + " cancellationToken";

    private const string LastProjectionArgument = "        Projection),";

    private const string LastTokenArgument = "    cancellationToken);";

    private const string WhenMissing = "if (existing is null)";

    public static void Emit(CodeWriter writer, RepositoryModel model, ActionModel action)
    {
        string set = "Rows()";
        string table = Table(model);
        string untracked = $"{GlobalNames.QueryableExtensions}.AsNoTracking({set})";
        string page = $"{GlobalNames.Task}<{GlobalNames.PagedResult}<{model.ContractType}>>";
        string byKey = $"entity => entity.{Identifiers.Escape(model.KeyProperty)}.Equals(id)";
        string byAlternateKey = $"entity => {EqualityEmitter.AlternateKeyIs(model,"entity")}";
        switch (action.Kind)
        {
            case ActionKind.GetById:
                writer.Open($"{GlobalNames.Task}<{model.ContractType}?> {action.InterfaceType}.GetAsync({action.ArgumentType} id, {Token})");
                writer.Line($"return {GlobalNames.QueryableExtensions}.FirstOrDefaultAsync(");
                writer.Line($"    {GlobalNames.Queryable}.Select(");
                writer.Line($"        {GlobalNames.Queryable}.Where(");
                writer.Line($"            {untracked},");
                writer.Line($"            {byKey}),");
                writer.Line(LastProjectionArgument);
                writer.Line(LastTokenArgument);
                break;

            case ActionKind.ExistsById:
                writer.Open($"{GlobalNames.Task}<bool> {action.InterfaceType}.ExistsAsync({action.ArgumentType} id, {Token})");
                writer.Line($"return {GlobalNames.QueryableExtensions}.AnyAsync({set}, {byKey}, cancellationToken);");
                break;

            case ActionKind.GetPage:
                writer.Open($"{page} {action.InterfaceType}.ListAsync(int page, int pageSize, {Token})");
                EmitPageQuery(writer, $"{GlobalNames.Queryable}.OrderBy({untracked}, entity => entity.{Identifiers.Escape(model.KeyProperty)})", "page", "pageSize");
                break;

            case ActionKind.GetFilteredPage or ActionKind.CountFiltered:
                EmitFiltered(writer, action, page, set, PagingEmitter.FilterPage(model, action.ArgumentType, "filter"));
                break;

            case ActionKind.Add:
                writer.Open($"async {GlobalNames.Task}<{model.ContractType}> {action.InterfaceType}.AddAsync({action.ArgumentType} values, {Token})");
                writer.Open($"if ({Identifiers.Escape(model.ContextName)}.Database.CurrentTransaction is null)");
                writer.Line($"throw new {GlobalNames.InvalidOperationException}(\"A {model.ContractName} is added inside a transaction, which the caller commits.\");");
                writer.Close();
                writer.Line();
                writer.Line($"{model.EntityType} entity = new() {{ {Initializer([.. Write(model, action).Values])} }};");
                writer.Line($"{table}.Add(entity);");
                writer.Line($"await {Identifiers.Escape(model.ContextName)}.SaveChangesAsync(cancellationToken);");
                EmitAddResult(writer, model, untracked);
                break;

            case ActionKind.DeleteById:
                writer.Open($"async {GlobalNames.Task}<bool> {action.InterfaceType}.DeleteAsync({action.ArgumentType} id, {Token})");
                writer.Line($"{model.EntityType}? existing = await {FirstOrDefault(set, byKey)};");
                EmitRemoval(writer, model);
                break;

            case ActionKind.DeleteByAlternateKey:
                writer.Open($"async {GlobalNames.Task}<bool> {action.InterfaceType}.DeleteAsync({action.ArgumentType} key, {Token})");
                EmitStagedOrStored(writer, model, FirstOrDefault(set, byAlternateKey));
                EmitRemoval(writer, model);
                break;

            case ActionKind.UpdateById:
                writer.Open($"async {GlobalNames.Task}<bool> {action.InterfaceType}.UpdateAsync({action.ArgumentType} id, {action.ValuesType} values, {action.VersionType} expectedVersion, {Token})");
                writer.Line($"{model.EntityType}? existing = await {FirstOrDefault(set, byKey)};");
                EmitNotFound(writer);
                UpdateEmitter.Emit(writer, model, Write(model, action));
                break;

            default:
                writer.Open($"async {GlobalNames.Task} {action.InterfaceType}.UpsertAsync({action.ArgumentType} key, {action.ValuesType} values, {Token})");
                EmitUpsert(writer, model, action, FirstOrDefault(set, byAlternateKey));
                break;
        }

        writer.Close();
    }

    private static void EmitFiltered(CodeWriter writer, ActionModel action, string page, string set, (string Page, string PageSize) read)
    {
        if (action.Kind == ActionKind.CountFiltered)
        {
            writer.Open($"{GlobalNames.Task}<int> {action.InterfaceType}.CountAsync({action.ArgumentType} filter, {Token})");
            writer.Line($"return {GlobalNames.QueryableExtensions}.CountAsync(ApplyFilter({set}, filter), cancellationToken);");
            return;
        }

        string untracked = $"{GlobalNames.QueryableExtensions}.AsNoTracking({set})";
        writer.Open($"{page} {action.InterfaceType}.ListAsync({action.ArgumentType} filter, {Token})");
        EmitPageQuery(writer, $"ApplySort(ApplyFilter({untracked}, filter), filter)", read.Page, read.PageSize);
    }

    private static void EmitAddResult(CodeWriter writer, RepositoryModel model, string untracked)
    {
        if (model.Projection is not { ReadsNavigations: true })
        {
            writer.Line("return s_toContract(entity);");
            return;
        }

        writer.Line($"return await {GlobalNames.QueryableExtensions}.FirstAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Select(");
        writer.Line($"        {GlobalNames.Queryable}.Where(");
        writer.Line($"            {untracked},");
        writer.Line($"            saved => saved.{Identifiers.Escape(model.KeyProperty)}.Equals(entity.{Identifiers.Escape(model.KeyProperty)})),");
        writer.Line(LastProjectionArgument);
        writer.Line(LastTokenArgument);
    }

    private static string FirstOrDefault(string set, string predicate)
    {
        return $"{GlobalNames.QueryableExtensions}.FirstOrDefaultAsync({set}, {predicate}, cancellationToken)";
    }

    private static void EmitStagedOrStored(CodeWriter writer, RepositoryModel model, string stored)
    {
        writer.Line($"{model.EntityType}? existing = {GlobalNames.Enumerable}.FirstOrDefault(");
        writer.Line($"    {Identifiers.Escape(model.ContextName)}.ChangeTracker.Entries<{model.EntityType}>(),");
        writer.Line($"    entry => entry.State == {GlobalNames.EntityState}.Added && {EqualityEmitter.AlternateKeyIs(model,"entry.Entity")})?.Entity");
        writer.Line($"    ?? await {stored};");
    }

    private static void EmitUpsert(CodeWriter writer, RepositoryModel model, ActionModel action, string stored)
    {
        string state = $"{Identifiers.Escape(model.ContextName)}.Entry(existing).State";
        WrittenValue[] written = [.. Write(model, action).Values.Where(value => value.Column != model.AlternateKeyProperty)];
        EmitStagedOrStored(writer, model, stored);
        writer.Open(WhenMissing);
        writer.Line($"{Table(model)}.Add(new() {{ {Initializer(written, $"{Identifiers.Escape(model.AlternateKeyProperty)} = key")} }});");
        writer.Line("return;");
        writer.Close();
        writer.Line();
        writer.Open($"if ({state} == {GlobalNames.EntityState}.Deleted)");
        writer.Line($"{state} = {GlobalNames.EntityState}.Modified;");
        writer.Close();
        if (written.Length > 0)
        {
            writer.Line();
        }

        foreach (WrittenValue value in written)
        {
            writer.Line($"existing.{Identifiers.Escape(value.Column)} = {WrittenValueEmitter.Read(value)};");
        }
    }

    private static void EmitPageQuery(CodeWriter writer, string ordered, string page, string pageSize)
    {
        writer.Line("return ToPageAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Select(");
        writer.Line($"        {ordered},");
        writer.Line(LastProjectionArgument);
        writer.Line($"    {page},");
        writer.Line($"    {pageSize},");
        writer.Line(LastTokenArgument);
    }

    private static void EmitRemoval(CodeWriter writer, RepositoryModel model)
    {
        EmitNotFound(writer);
        writer.Line($"{Table(model)}.Remove(existing);");
        writer.Line("return true;");
    }

    private static void EmitNotFound(CodeWriter writer)
    {
        writer.Open(WhenMissing);
        writer.Line("return false;");
        writer.Close();
        writer.Line();
    }

    private static string Table(RepositoryModel model)
    {
        return $"{Identifiers.Escape(model.ContextName)}.Set<{model.EntityType}>()";
    }

    private static WriteModel Write(RepositoryModel model, ActionModel action)
    {
        return model.Writes.First(write => write.ValuesType == action.ValuesType);
    }

    private static string Initializer(WrittenValue[] written, params string[] extra)
    {
        return string.Join(", ", written.Select(value => $"{Identifiers.Escape(value.Column)} = {WrittenValueEmitter.Read(value)}").Concat(extra));
    }
}
