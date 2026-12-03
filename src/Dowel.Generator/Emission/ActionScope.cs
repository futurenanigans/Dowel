using System.Linq;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// One action method being written: where it is written, the repository it belongs to and the action it implements.
internal sealed record ActionScope(CodeWriter Writer, RepositoryModel Model, ActionModel Action);

// The names and query fragments the action methods are built from. Reads and lookups start from Rows(), so
// ShapeQuery applies to them.
internal static class ActionFragments
{
    public const string Token = GlobalNames.CancellationToken + " cancellationToken";

    public const string LastProjectionArgument = "        Projection),";

    public const string LastTokenArgument = "    cancellationToken);";

    public const string Set = "Rows()";

    public const string Untracked = GlobalNames.QueryableExtensions + ".AsNoTracking(" + Set + ")";

    public const string IdArgument = "id";

    public const string WhenMissing = "if (existing is null)";

    public const string ReturnFound = "return true;";

    public static string FirstOrDefault(string predicate)
    {
        return $"{GlobalNames.QueryableExtensions}.FirstOrDefaultAsync({Set}, {predicate}, cancellationToken)";
    }

    public static string Key(RepositoryModel model)
    {
        return Identifiers.Escape(model.KeyProperty);
    }

    public static string Context(RepositoryModel model)
    {
        return Identifiers.Escape(model.ContextName);
    }

    public static string Table(RepositoryModel model)
    {
        return $"{Context(model)}.Set<{model.EntityType}>()";
    }

    public static string ByKey(RepositoryModel model)
    {
        return $"entity => entity.{Key(model)}.Equals({IdArgument})";
    }

    public static string ByAlternateKey(RepositoryModel model)
    {
        return $"entity => {EqualityEmitter.AlternateKeyIs(model, "entity")}";
    }

    public static WriteModel Write(ActionScope scope)
    {
        return scope.Model.Writes.First(write => write.ValuesType == scope.Action.ValuesType);
    }
}
