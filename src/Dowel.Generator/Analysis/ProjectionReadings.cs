using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// A constructor parameter or settable property of a contract, with the contract that declares it.
internal sealed record ContractMember(ISymbol Symbol, string Name, ITypeSymbol Type, INamedTypeSymbol Owner);

// A contract member with the column it reads and the contracts the read is nested in.
internal sealed record MemberReading(ContractMember Member, ColumnPath Column, ContractTrail Trail)
{
    public string Path => $"{Trail.Display}.{Member.Name}";

    public string ColumnName => Column.Path;

    public string ColumnType => Symbols.Short(Column.Leaf.Type);

    public bool IsInside(INamedTypeSymbol contract)
    {
        return Trail.Contains(contract);
    }

    public MemberShape Classify(Compilation compilation)
    {
        return MemberShapes.Classify(compilation, Member.Type, Column);
    }

    public ProjectedValue Read(MemberShape shape, ContractProjection? nested)
    {
        return Column.Read(shape, nested);
    }

    public ContractTrail Into(INamedTypeSymbol contract)
    {
        return Trail.Into(Path, contract);
    }
}

// The contracts from the repository's own down to the one being read, and the dotted member path that led there. A
// contract that is already on the trail would be projected inside itself.
internal sealed record ContractTrail(ImmutableArray<INamedTypeSymbol> Contracts, string Display)
{
    public bool IsRoot => Contracts.Length == 1;

    public static ContractTrail Root(INamedTypeSymbol contract)
    {
        return new ContractTrail([contract], contract.Name);
    }

    public bool Contains(INamedTypeSymbol contract)
    {
        return Contracts.Contains(contract, SymbolEqualityComparer.Default);
    }

    public ContractTrail Into(string display, INamedTypeSymbol contract)
    {
        return new ContractTrail(Contracts.Add(contract), display);
    }
}
