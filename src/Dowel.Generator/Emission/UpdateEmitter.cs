using System.Linq;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the body of a generated UpdateAsync after the row is found: the version the caller read becomes the token's
// original value, each plain value is written and marked modified, and each Optional value only when it is set.
internal static class UpdateEmitter
{
    // With no plain value, a patch that sets nothing stages nothing, and the version is compared at once by the
    // property's EF Core value comparer, which compares a byte[] token by content. Marking a store-generated rowversion
    // modified instead would make the save write it.
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.GeneratedUpdateTests.EmptyPatchWithAStaleVersionThrowsAtOnce"}
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.GeneratedUpdateTests.EmptyPatchWithTheCurrentVersionStagesNothing"}
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.GeneratedUpdateTests.EmptyPatchComparesAByteArrayVersionByContent"}
    public static void Emit(CodeWriter writer, RepositoryModel model, WriteModel write)
    {
        string version = $"entry.Property(entity => entity.{Identifiers.Escape(model.VersionProperty)})";
        writer.Line($"{GlobalNames.EntityEntry}<{model.EntityType}> entry = {Identifiers.Escape(model.ContextName)}.Entry(existing);");
        if (!write.HasPlainValue)
        {
            string[] set = [.. write.Values.Select(value => $"values.{Identifiers.Escape(value.Property)}.HasValue")];
            if (set.Length > 0)
            {
                writer.Open($"if (!({string.Join(" || ", set)}))");
            }

            writer.Open($"if (!{version}.Metadata.GetValueComparer().Equals(existing.{Identifiers.Escape(model.VersionProperty)}, expectedVersion))");
            writer.Line($"throw new {GlobalNames.DbUpdateConcurrencyException}(\"The {model.ContractName} changed since it was read.\");");
            writer.Close();
            writer.Line();
            writer.Line(ActionFragments.ReturnFound);
            if (set.Length == 0)
            {
                return;
            }

            writer.Close();
            writer.Line();
        }

        writer.Line($"{version}.OriginalValue = expectedVersion;");
        foreach (WrittenValue value in write.Values)
        {
            EmitValue(writer, value);
        }

        writer.Line(ActionFragments.ReturnFound);
    }

    private static void EmitValue(CodeWriter writer, WrittenValue value)
    {
        if (value.IsOptional)
        {
            writer.Open($"if ({WrittenValueEmitter.Values(value)}.HasValue)");
        }

        writer.Line($"existing.{Identifiers.Escape(value.Column)} = {WrittenValueEmitter.Read(value)};");
        writer.Line($"entry.Property(entity => entity.{Identifiers.Escape(value.Column)}).IsModified = true;");
        if (value.IsOptional)
        {
            writer.Close();
        }
    }
}
