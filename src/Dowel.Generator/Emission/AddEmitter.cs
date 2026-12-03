using System.Linq;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the generated AddAsync, which saves inside the caller's transaction to obtain the key. An insert whose
// projection reads through a navigation reads the saved row back, because the entity it saved has no navigation
// loaded. Initializer is the object initializer an insert builds its entity with, which an upsert also writes.
internal static class AddEmitter
{
    public static void Emit(ActionScope scope)
    {
        CodeWriter writer = scope.Writer;
        RepositoryModel model = scope.Model;
        string context = ActionFragments.Context(model);
        writer.Open($"async {GlobalNames.Task}<{model.ContractType}> {scope.Action.InterfaceType}.AddAsync({scope.Action.ArgumentType} values, {ActionFragments.Token})");
        writer.Open($"if ({context}.Database.CurrentTransaction is null)");
        writer.Line($"throw new {GlobalNames.InvalidOperationException}(\"A {model.ContractName} is added inside a transaction, which the caller commits.\");");
        writer.Close();
        writer.Line();
        writer.Line($"{model.EntityType} entity = new() {{ {Initializer([.. ActionFragments.Write(scope).Values])} }};");
        writer.Line($"{ActionFragments.Table(model)}.Add(entity);");
        writer.Line($"await {context}.SaveChangesAsync(cancellationToken);");
        if (model.Projection is not { ReadsNavigations: true })
        {
            writer.Line("return s_toContract(entity);");
            return;
        }

        string key = ActionFragments.Key(model);
        writer.Line($"return await {GlobalNames.QueryableExtensions}.FirstAsync(");
        writer.Line($"    {GlobalNames.Queryable}.Select(");
        writer.Line($"        {GlobalNames.Queryable}.Where(");
        writer.Line($"            {ActionFragments.Untracked},");
        writer.Line($"            saved => saved.{key}.Equals(entity.{key})),");
        writer.Line(ActionFragments.LastProjectionArgument);
        writer.Line(ActionFragments.LastTokenArgument);
    }

    public static string Initializer(WrittenValue[] written, params string[] extra)
    {
        return string.Join(CodeWriter.ListSeparator, written.Select(value => $"{Identifiers.Escape(value.Column)} = {WrittenValueEmitter.Read(value)}").Concat(extra));
    }
}
