using Microsoft.CodeAnalysis;

namespace Dowel.Generator.Analysis;

// Finds the column a contract member reads. A member of the repository's own contract reads the column [MapColumn]
// names for it, and a member of a nested contract reads the column of its own name. A member with no column is
// reported and has no reading.
internal sealed class ProjectionColumns(RepositoryScope scope, ProjectionReport report)
{
    public MemberReading? Find(ContractMember member, ITypeSymbol row, ContractTrail trail)
    {
        string columnName = trail.IsRoot ? scope.Columns.MappedColumn(member.Name) : member.Name;
        if (Navigations.Resolve(row, columnName, out string failure) is { } column)
        {
            return new MemberReading(member, column, trail);
        }

        report.MissingColumn(member, row, columnName, failure);
        return null;
    }
}
