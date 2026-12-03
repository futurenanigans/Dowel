using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the generated methods that change rows. The insert, the update and the bodies of the writes by alternate
// key have their own emitters. The lookups before an update or a delete start from Rows(), and a removal goes to the DbSet.
internal static class WriteActionEmitter
{
    public static void Emit(ActionScope scope)
    {
        CodeWriter writer = scope.Writer;
        RepositoryModel model = scope.Model;
        ActionModel action = scope.Action;
        string id = $"{action.ArgumentType} {ActionFragments.IdArgument}";
        string key = $"{action.ArgumentType} {EqualityEmitter.KeyArgument}";
        switch (action.Kind)
        {
            case ActionKind.Add:
                AddEmitter.Emit(scope);
                break;

            case ActionKind.DeleteById:
                writer.Open($"async {GlobalNames.Task}<bool> {action.InterfaceType}.DeleteAsync({id}, {ActionFragments.Token})");
                writer.Line($"{model.EntityType}? existing = await {ActionFragments.FirstOrDefault(ActionFragments.ByKey(model))};");
                EmitRemoval(scope);
                break;

            case ActionKind.UpdateById:
                writer.Open($"async {GlobalNames.Task}<bool> {action.InterfaceType}.UpdateAsync({id}, {action.ValuesType} values, {action.VersionType} expectedVersion, {ActionFragments.Token})");
                writer.Line($"{model.EntityType}? existing = await {ActionFragments.FirstOrDefault(ActionFragments.ByKey(model))};");
                EmitNotFound(writer);
                UpdateEmitter.Emit(writer, model, ActionFragments.Write(scope));
                break;

            case ActionKind.DeleteByAlternateKey:
                writer.Open($"async {GlobalNames.Task}<bool> {action.InterfaceType}.DeleteAsync({key}, {ActionFragments.Token})");
                AlternateKeyWriteEmitter.EmitStagedOrStored(scope);
                EmitRemoval(scope);
                break;

            default:
                writer.Open($"async {GlobalNames.Task} {action.InterfaceType}.UpsertAsync({key}, {action.ValuesType} values, {ActionFragments.Token})");
                AlternateKeyWriteEmitter.EmitUpsert(scope);
                break;
        }
    }

    private static void EmitRemoval(ActionScope scope)
    {
        EmitNotFound(scope.Writer);
        scope.Writer.Line($"{ActionFragments.Table(scope.Model)}.Remove(existing);");
        scope.Writer.Line(ActionFragments.ReturnFound);
    }

    private static void EmitNotFound(CodeWriter writer)
    {
        writer.Open(ActionFragments.WhenMissing);
        writer.Line("return false;");
        writer.Close();
        writer.Line();
    }
}
