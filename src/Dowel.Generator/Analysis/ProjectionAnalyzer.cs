using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads how the entity becomes the contract. The contract is built with its public constructor that takes the most
// parameters, and every other public settable property is set in an object initializer. Each member reads the entity
// property of its name, or the column or dotted path [MapColumn] names for it. A member whose type is a contract class
// is projected from a navigation by the same rules with plain names, and a collection of them from a collection
// navigation. The projection is returned only when nothing in it is an error.
internal sealed class ProjectionAnalyzer
{
    private readonly RepositoryScope _scope;
    private readonly ProjectionReport _report;
    private readonly ProjectionColumns _columns;
    private bool _readsNavigations;

    private ProjectionAnalyzer(RepositoryScope scope)
    {
        _scope = scope;
        _report = new ProjectionReport(scope);
        _columns = new ProjectionColumns(scope, _report);
    }

    public static ProjectionModel? Read(INamedTypeSymbol contract, RepositoryScope scope)
    {
        int errorsBefore = scope.Diagnostics.ErrorCount;
        ProjectionAnalyzer analyzer = new(scope);
        ContractProjection? projection = analyzer.ReadContract(contract, scope.Entity, ContractTrail.Root(contract));
        return projection is not null && scope.Diagnostics.ErrorCount == errorsBefore
            ? new ProjectionModel(projection, analyzer._readsNavigations)
            : null;
    }

    private ContractProjection? ReadContract(INamedTypeSymbol contract, ITypeSymbol row, ContractTrail trail)
    {
        if (ContractMembers.Read(contract, out string failure) is not { } target)
        {
            _report.CannotGenerate(failure);
            return null;
        }

        return target.Project(member => ReadMember(member, row, trail));
    }

    private ProjectedValue? ReadMember(ContractMember member, ITypeSymbol row, ContractTrail trail)
    {
        if (_columns.Find(member, row, trail) is not { } reading || Project(reading) is not { } value)
        {
            return null;
        }

        _readsNavigations |= value.ReadsNavigation;
        return value;
    }

    private ProjectedValue? Project(MemberReading reading)
    {
        MemberShape shape = reading.Classify(_scope.Compilation);
        if (!_report.Fits(reading, shape))
        {
            return null;
        }

        return shape is { Contract: { } contract, Row: { } row }
            ? ReadNested(reading, shape, contract, row)
            : reading.Read(shape, null);
    }

    private ProjectedValue? ReadNested(MemberReading reading, MemberShape shape, INamedTypeSymbol contract, ITypeSymbol row)
    {
        if (reading.IsInside(contract))
        {
            _report.CannotGenerate($"'{reading.Path}' projects '{contract.Name}' inside itself");
            return null;
        }

        ContractProjection? projection = ReadContract(contract, row, reading.Into(contract));
        return projection is null ? null : reading.Read(shape, projection);
    }
}
