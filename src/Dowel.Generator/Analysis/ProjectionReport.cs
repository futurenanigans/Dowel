using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;

namespace Dowel.Generator.Analysis;

// Reports what stops a contract from being projected, on the member or the [MapColumn] attribute that causes it. The
// message arguments are shaped here, so ProjectionAnalyzer names only the cause. Fits says whether a member can read
// its column; a member that drops a null is reported and still read.
internal sealed class ProjectionReport(RepositoryScope scope)
{
    public void CannotGenerate(string reason)
    {
        scope.Diagnostics.Add(Diagnostics.CannotGenerate, scope.Repository.Name, reason);
    }

    public void MissingColumn(ContractMember member, ITypeSymbol row, string columnName, string failure)
    {
        if (Navigations.IsPath(columnName) && scope.Columns.MappingOf(member.Name) is { } attribute)
        {
            scope.Diagnostics.Add(attribute, Diagnostics.MappingTargetNotFound, KnownTypes.MapColumnName, scope.Repository.Name, columnName, failure);
            return;
        }

        scope.Diagnostics.Add(member.Symbol, Diagnostics.ContractParameterWithoutColumn, member.Name, member.Owner.Name, columnName, row.Name);
    }

    public bool Fits(MemberReading reading, MemberShape shape)
    {
        ContractMember member = reading.Member;
        string type = Symbols.Short(member.Type);
        if (shape.DoesNotConvertReason is { } reason)
        {
            scope.Diagnostics.Add(member.Symbol, Diagnostics.ColumnDoesNotConvert, reading.ColumnName, reading.ColumnType, member.Name, type, reason);
            return false;
        }

        if (shape.DropsNull)
        {
            scope.Diagnostics.Add(member.Symbol, Diagnostics.NullableColumnIntoNonNullableMember, reading.ColumnName, member.Name, type);
        }

        return true;
    }
}
