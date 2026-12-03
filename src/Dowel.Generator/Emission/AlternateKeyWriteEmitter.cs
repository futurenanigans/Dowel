using System.Linq;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the generated upsert and delete by alternate key. Both look among the inserts the context has staged before
// they query: the upsert changes the staged row and keeps a row staged for deletion, and the delete takes the staged
// insert back out of the context.
internal static class AlternateKeyWriteEmitter
{
    public static void EmitStagedOrStored(ActionScope scope)
    {
        CodeWriter writer = scope.Writer;
        RepositoryModel model = scope.Model;
        writer.Line($"{model.EntityType}? existing = {GlobalNames.Enumerable}.FirstOrDefault(");
        writer.Line($"    {ActionFragments.Context(model)}.ChangeTracker.Entries<{model.EntityType}>(),");
        writer.Line($"    entry => entry.State == {GlobalNames.EntityState}.Added && {EqualityEmitter.AlternateKeyIs(model, "entry.Entity")})?.Entity");
        writer.Line($"    ?? await {ActionFragments.FirstOrDefault(ActionFragments.ByAlternateKey(model))};");
    }

    public static void EmitUpsert(ActionScope scope)
    {
        CodeWriter writer = scope.Writer;
        RepositoryModel model = scope.Model;
        string state = $"{ActionFragments.Context(model)}.Entry(existing).State";
        WrittenValue[] written = [.. ActionFragments.Write(scope).Values.Where(value => value.Column != model.AlternateKeyProperty)];
        EmitStagedOrStored(scope);
        writer.Open(ActionFragments.WhenMissing);
        writer.Line($"{ActionFragments.Table(model)}.Add(new() {{ {AddEmitter.Initializer(written, $"{Identifiers.Escape(model.AlternateKeyProperty)} = {EqualityEmitter.KeyArgument}")} }});");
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
}
