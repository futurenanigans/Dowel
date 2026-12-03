using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Emission;

// Writes the test of a column against a value for equality: == where the column's type has the operator, and a call
// to Equals where it is a struct that declares none taking the struct on both sides, which == does not compile for.
internal static class EqualityEmitter
{
    public const string KeyArgument = "key";

    public static string Compare(string column, string value, bool lacksOperator)
    {
        return lacksOperator ? $"{column}.Equals({value})" : $"{column} == {value}";
    }

    public static string AlternateKeyIs(RepositoryModel model, string row)
    {
        return Compare($"{row}.{Identifiers.Escape(model.AlternateKeyProperty)}", KeyArgument, model.AlternateKeyLacksEqualityOperator);
    }
}
