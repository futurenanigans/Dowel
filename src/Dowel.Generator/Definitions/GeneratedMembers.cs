namespace Dowel.Generator.Definitions;

// The member names the generated half of a repository class declares. A member of the same name in the hand-written
// half is error DWL015, except a partial ShapeQuery, which is the hook the generated declaration leaves for it.
internal static class GeneratedMembers
{
    public const string Projection = "Projection";

    public const string CompiledProjection = "s_toContract";

    public const string Register = "Register";

    public const string ToPageAsync = "ToPageAsync";

    public const string ApplyFilter = "ApplyFilter";

    public const string ApplySort = "ApplySort";

    public const string VerifyModel = "VerifyModel";

    public const string Rows = "Rows";

    public const string ShapeQuery = "ShapeQuery";

    public static bool IsReserved(string name)
    {
        return name is Projection or CompiledProjection or Register or ToPageAsync or ApplyFilter or ApplySort or VerifyModel or Rows or ShapeQuery;
    }
}
