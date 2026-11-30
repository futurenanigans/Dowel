using System.Collections.Generic;
using System.Linq;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes VerifyModel, which a consumer's test calls with the DbContext's model to compare what the generator assumed
// from the entity class with what EF Core configured, including OnModelCreating: the primary key the lookups use, a
// unique key or index on the alternate key, the concurrency token the update checks, and that every insert writes
// each required column the model does not fill in itself. Every mismatch is listed in one InvalidOperationException.
internal static class ModelCheckEmitter
{
    private const string Metadata = "global::Microsoft.EntityFrameworkCore.Metadata";

    public static void Emit(CodeWriter writer, RepositoryModel model)
    {
        writer.Separate();
        writer.Open($"internal static void VerifyModel({Metadata}.IModel model)");
        writer.Line($"{GlobalNames.ArgumentNullException}.ThrowIfNull(model);");
        writer.Line($"{Metadata}.IEntityType entity = model.FindEntityType(typeof({model.EntityType}))");
        writer.Line($"    ?? throw new {GlobalNames.InvalidOperationException}(\"The model has no entity type '{model.EntityType}', which {model.ClassName} stores.\");");
        writer.Line($"{GlobalNames.List}<string> problems = new();");
        EmitKey(writer, model);
        EmitAlternateKey(writer, model);
        EmitVersion(writer, model);
        EmitInserts(writer, model);
        writer.Line();
        writer.Open("if (problems.Count > 0)");
        writer.Line($"throw new {GlobalNames.InvalidOperationException}(\"{model.ClassName} does not match the model: \" + string.Join(\" \", problems));");
        writer.Close();
        writer.Close();
    }

    private static void EmitKey(CodeWriter writer, RepositoryModel model)
    {
        if (model.KeyProperty.Length == 0)
        {
            return;
        }

        writer.Line();
        writer.Line($"{Metadata}.IKey? key = entity.FindPrimaryKey();");
        writer.Open($"if (key is null || key.Properties.Count != 1 || key.Properties[0].Name != \"{model.KeyProperty}\")");
        writer.Line($"problems.Add(\"The primary key is not '{model.KeyProperty}' alone, which the generated code looks rows up by; set Key on [GeneratedRepository].\");");
        writer.Close();
    }

    private static void EmitAlternateKey(CodeWriter writer, RepositoryModel model)
    {
        if (model.AlternateKeyProperty.Length == 0)
        {
            return;
        }

        string unique = "index => index.IsUnique && index.Properties.Count == 1 && object.ReferenceEquals(index.Properties[0], alternateKey)";
        writer.Line();
        writer.Line($"{Metadata}.IProperty? alternateKey = entity.FindProperty(\"{model.AlternateKeyProperty}\");");
        writer.Open($"if (alternateKey is null || (entity.FindKey(alternateKey) is null && !{GlobalNames.Enumerable}.Any(entity.GetIndexes(), {unique})))");
        writer.Line($"problems.Add(\"'{model.AlternateKeyProperty}' has no unique index or alternate key of its own, so an upsert can insert a second row with the same key.\");");
        writer.Close();
    }

    private static void EmitVersion(CodeWriter writer, RepositoryModel model)
    {
        if (model.VersionProperty.Length == 0)
        {
            return;
        }

        writer.Line();
        writer.Open($"if (entity.FindProperty(\"{model.VersionProperty}\") is not {{ IsConcurrencyToken: true }})");
        writer.Line($"problems.Add(\"'{model.VersionProperty}' is not a concurrency token in the model, so an update cannot tell that the row changed.\");");
        writer.Close();
    }

    private static void EmitInserts(CodeWriter writer, RepositoryModel model)
    {
        Insert[] inserts = [.. Inserts(model)];
        if (inserts.Length == 0)
        {
            return;
        }

        writer.Line();
        writer.Open($"foreach ({Metadata}.IProperty property in entity.GetProperties())");
        writer.Open($"if (property.IsShadowProperty() || property.IsNullable || property.IsConcurrencyToken || property.ValueGenerated != {Metadata}.ValueGenerated.Never)");
        writer.Line("continue;");
        writer.Close();
        foreach (Insert insert in inserts)
        {
            string problem = $"problems.Add(\"An insert of '{insert.ValuesType}' leaves required column '\" + property.Name + \"' at its default, and the model gives it no value of its own.\");";
            writer.Line();
            if (insert.Columns.Length == 0)
            {
                writer.Line(problem);
                continue;
            }

            writer.Open($"if ({string.Join(" && ", insert.Columns.Select(column => $"property.Name != \"{column}\""))})");
            writer.Line(problem);
            writer.Close();
        }

        writer.Close();
    }

    private static IEnumerable<Insert> Inserts(RepositoryModel model)
    {
        foreach (ActionModel action in model.Actions.Where(action => action.Kind is ActionKind.Add or ActionKind.UpsertByAlternateKey))
        {
            IEnumerable<string> written = model.Writes.First(write => write.ValuesType == action.ValuesType).Values.Select(value => value.Column);
            string[] columns = action.Kind == ActionKind.UpsertByAlternateKey ? [.. written, model.AlternateKeyProperty] : [.. written];
            yield return new Insert(Short(action.ValuesType), columns);
        }
    }

    private static string Short(string qualified)
    {
        return qualified.Substring(qualified.LastIndexOf('.') + 1);
    }

    private sealed record Insert(string ValuesType, string[] Columns);
}
