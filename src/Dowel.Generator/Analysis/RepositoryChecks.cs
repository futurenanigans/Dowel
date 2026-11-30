using System.Linq;
using Microsoft.CodeAnalysis;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Runs every check on a repository class that can be generated, in the order their findings depend on: the keys, the
// projection, whether each action fits them, the member names, the unused mappings, and then the model. A projection
// that no generated action reads is still built for the hand-written half, with its errors left unreported.
internal static class RepositoryChecks
{
    public static RepositoryModel Run(RepositoryScope scope, RepositoryDeclaration declared, INamedTypeSymbol contract, string contextName)
    {
        INamedTypeSymbol repository = scope.Repository;
        INamedTypeSymbol[] generated = [.. declared.Requested.Where(action => !IsHandWritten(repository, action))];
        EntityKeys keys = KeyAnalyzer.Read(repository, declared.Attribute, scope.Entity, scope.Diagnostics);
        RepositoryScope projectionScope = generated.Any(StorageActions.ReadsProjection) ? scope : scope with { Diagnostics = new DiagnosticBag(Location.None) };
        ProjectionModel? projection = ProjectionAnalyzer.Read(contract, projectionScope);
        KeyFit.Report(scope, generated, keys, projection);
        ReservedMembers.Report(scope);
        scope.Columns.ReportUnused(scope, contract, declared.Requested);
        return RepositoryModels.Build(scope, contract, contextName, new GeneratedActions(generated, keys, projection));
    }

    private static bool IsHandWritten(INamedTypeSymbol repository, INamedTypeSymbol action)
    {
        return action.GetMembers().OfType<IMethodSymbol>().All(method => repository.FindImplementationForInterfaceMember(method) is not null);
    }
}
