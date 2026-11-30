using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// The members a projection sets on a contract: the parameters of its public constructor that takes the most, other
// than a copy constructor, and every other public property with a public set or init accessor. A property is a
// parameter's when their names match without case, as a record's positional properties do.
internal static class ContractMembers
{
    public static ContractTarget? Read(INamedTypeSymbol contract, out string failure)
    {
        IMethodSymbol? constructor = contract.InstanceConstructors
            .Where(candidate => candidate.DeclaredAccessibility == Accessibility.Public)
            .Where(candidate => candidate.Parameters.Length != 1 || !SymbolEqualityComparer.Default.Equals(candidate.Parameters[0].Type, contract))
            .OrderByDescending(candidate => candidate.Parameters.Length)
            .FirstOrDefault();
        if (constructor is null)
        {
            failure = $"'{contract.Name}' has no public constructor to project into";
            return null;
        }

        IPropertySymbol[] initialized = [.. Symbols.SettableProperties(contract).Where(property => !constructor.Parameters.Any(
            parameter => string.Equals(parameter.Name, property.Name, StringComparison.OrdinalIgnoreCase)))];
        if (constructor.Parameters.Length == 0 && initialized.Length == 0)
        {
            failure = $"'{contract.Name}' has no constructor parameter or settable property to project into";
            return null;
        }

        failure = string.Empty;
        return new ContractTarget(contract, constructor.Parameters, initialized);
    }
}

internal sealed record ContractTarget(INamedTypeSymbol Contract, ImmutableArray<IParameterSymbol> Parameters, IPropertySymbol[] Initialized)
{
    public ContractProjection Project(Func<ContractMember, ProjectedValue?> read)
    {
        List<ProjectedValue> arguments = [];
        foreach (IParameterSymbol parameter in Parameters)
        {
            if (read(new ContractMember(parameter, parameter.Name, parameter.Type, Contract)) is { } value)
            {
                arguments.Add(value);
            }
        }

        List<ProjectedMember> initializers = [];
        foreach (IPropertySymbol property in Initialized)
        {
            if (read(new ContractMember(property, property.Name, property.Type, Contract)) is { } value)
            {
                initializers.Add(new ProjectedMember(property.Name, value));
            }
        }

        return new ContractProjection(
            Symbols.QualifiedWithoutAnnotation(Contract),
            new EquatableArray<ProjectedValue>([.. arguments]),
            new EquatableArray<ProjectedMember>([.. initializers]));
    }
}
