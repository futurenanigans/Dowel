using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes Rows, the query every generated read and lookup starts from, and the ShapeQuery partial method it calls. The
// hand-written half implements ShapeQuery to add a condition or an Include to all of them at once; when it does not,
// the compiler removes the call.
// The declaration is an instance method so an implementation can read the repository's own state, and a partial
// implementation cannot be made static on its own. The attribute on the declaration applies to the implementation
// too, so CA1822 does not report one that reads no instance member.
// test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.RepositoryGeneratorTests.PartialShapeQueryIsTheHookEveryGeneratedQueryStartsFrom"}
internal static class QueryHookEmitter
{
    private const string StaticHookJustification = "The hook is an instance method so that an implementation can read the repository's state.";

    public static void Emit(CodeWriter writer, RepositoryModel model)
    {
        string query = $"{GlobalNames.IQueryable}<{model.EntityType}>";
        writer.Separate();
        writer.Line($"[{GlobalNames.SuppressMessage}(\"Performance\", \"CA1822:Mark members as static\", Justification = \"{StaticHookJustification}\")]");
        writer.Line($"partial void ShapeQuery(ref {query} query);");
        writer.Line();
        writer.Open($"private {query} Rows()");
        writer.Line($"{query} rows = {Identifiers.Escape(model.ContextName)}.Set<{model.EntityType}>();");
        writer.Line("ShapeQuery(ref rows);");
        writer.Line("return rows;");
        writer.Close();
    }
}
