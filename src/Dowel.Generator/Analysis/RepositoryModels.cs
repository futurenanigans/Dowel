using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Assembles the RepositoryModel the emitter writes from what was read about one repository class: its names, the
// interfaces it is registered under, its generated actions, and what each values type writes and each filter type
// matches. Reading the values and filter types reports their diagnostics. A class that cannot be generated gets an
// empty model, so the analysis still carries its diagnostics. GeneratedActions carries the actions the class leaves
// to the generator, the keys the entity offers them, and the projection when the contract can be projected.
internal static class RepositoryModels
{
    public static RepositoryModel Build(RepositoryScope scope, INamedTypeSymbol contract, string contextName, GeneratedActions generated)
    {
        INamedTypeSymbol repository = scope.Repository;
        EntityKeys keys = generated.Keys;
        return new RepositoryModel(
            NamespaceOf(repository),
            repository.Name,
            EntityType: Symbols.Qualified(scope.Entity),
            ContractType: Symbols.QualifiedWithoutAnnotation(contract),
            ContractName: contract.Name,
            ContextName: contextName,
            KeyProperty: keys.Key?.Name ?? string.Empty,
            AlternateKeyProperty: keys.AlternateKey?.Name ?? string.Empty,
            AlternateKeyLacksEqualityOperator: keys.AlternateKeyLacksEqualityOperator,
            VersionProperty: keys.Version?.Name ?? string.Empty,
            SetOnSave: new EquatableArray<string>([.. scope.SetOnSave]),
            Projection: generated.Projection,
            HasRegistration: scope.Compilation.GetTypeByMetadataName(KnownTypes.ServiceCollection) is not null,
            Actions: new EquatableArray<ActionModel>([.. generated.Actions.Select(StorageActions.ToModel)]),
            Writes: WriteAnalyzer.ReadAll(generated.Actions, keys, scope),
            Interfaces: new EquatableArray<string>([.. repository.AllInterfaces
                .Where(registered => !Symbols.IsInSystemNamespace(registered) && !IsMarker(registered))
                .OrderBy(StorageActions.RegistrationOrder)
                .ThenBy(Symbols.Qualified, StringComparer.Ordinal)
                .Select(Symbols.Qualified)]),
            Filters: FilterRequests.Read(generated.Actions, contract, scope));
    }

    public static RepositoryModel Empty(INamedTypeSymbol repository)
    {
        return new RepositoryModel(
            NamespaceOf(repository),
            repository.Name,
            EntityType: string.Empty,
            ContractType: string.Empty,
            ContractName: string.Empty,
            ContextName: string.Empty,
            KeyProperty: string.Empty,
            AlternateKeyProperty: string.Empty,
            AlternateKeyLacksEqualityOperator: false,
            VersionProperty: string.Empty,
            SetOnSave: default,
            Projection: null,
            HasRegistration: false,
            Actions: default,
            Writes: default,
            Interfaces: default,
            Filters: default);
    }

    private static string NamespaceOf(INamedTypeSymbol repository)
    {
        return repository.ContainingNamespace.IsGlobalNamespace ? string.Empty : repository.ContainingNamespace.ToDisplayString();
    }

    private static bool IsMarker(INamedTypeSymbol contract)
    {
        return contract.GetMembers().Length == 0 && contract.AllInterfaces.All(inherited => inherited.GetMembers().Length == 0);
    }
}

internal sealed record GeneratedActions(INamedTypeSymbol[] Actions, EntityKeys Keys, ProjectionModel? Projection);
