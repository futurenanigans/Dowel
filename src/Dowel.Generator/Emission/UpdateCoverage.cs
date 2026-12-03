using System.Collections.Generic;
using System.Linq;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// The columns one action writes to a row that already exists: every column of an update's values type, and those of
// an upsert's values type except the alternate key, which an upsert sets only when it inserts. Write is the word the
// VerifyModel message names the action by, and ValuesType the short name it shows.
internal sealed record UpdateCoverage(string Write, string ValuesType, string[] Columns);

internal static class UpdateCoverages
{
    public static IEnumerable<UpdateCoverage> Of(RepositoryModel model)
    {
        foreach (ActionModel action in model.Actions.Where(action => action.Kind is ActionKind.UpdateById or ActionKind.UpsertByAlternateKey))
        {
            bool upserts = action.Kind == ActionKind.UpsertByAlternateKey;
            WriteModel write = model.Writes.First(write => write.ValuesType == action.ValuesType);
            string[] columns = [.. write.Values
                .Select(value => value.Column)
                .Where(column => !upserts || column != model.AlternateKeyProperty)];
            if (columns.Length > 0)
            {
                yield return new UpdateCoverage(upserts ? "upsert" : "update", write.ShortName, columns);
            }
        }
    }
}
