using System.Collections.Generic;
using System.Linq;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// The columns one inserting action does not leave at their default: the ones its values type writes, the alternate
// key an upsert sets from its argument, and the ones the context sets on save. ValuesType is the short name the
// VerifyModel message shows.
internal sealed record InsertCoverage(string ValuesType, string[] Columns);

internal static class InsertCoverages
{
    public static IEnumerable<InsertCoverage> Of(RepositoryModel model)
    {
        foreach (ActionModel action in model.Actions.Where(action => action.Kind is ActionKind.Add or ActionKind.UpsertByAlternateKey))
        {
            IEnumerable<string> written = model.Writes.First(write => write.ValuesType == action.ValuesType).Values.Select(value => value.Column);
            IEnumerable<string> key = action.Kind == ActionKind.UpsertByAlternateKey ? [model.AlternateKeyProperty] : [];
            yield return new InsertCoverage(Short(action.ValuesType), [.. written, .. key, .. model.SetOnSave]);
        }
    }

    private static string Short(string qualified)
    {
        return qualified.Substring(qualified.LastIndexOf('.') + 1);
    }
}
