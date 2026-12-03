using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Dowel.Generator.Definitions;
using Dowel.Generator.Model;

namespace Dowel.Generator.Analysis;

// Reads a [GeneratedRepository] class into a RepositoryModel. A class whose declaration cannot be generated gets
// DWL001 and an empty model; any other class goes through RepositoryChecks.
internal static class RepositoryAnalyzer
{
    public static RepositoryAnalysis? Read(GeneratorAttributeSyntaxContext context)
    {
        if (context.TargetSymbol is not INamedTypeSymbol repository || context.TargetNode is not ClassDeclarationSyntax declaration)
        {
            return null;
        }

        DiagnosticBag diagnostics = new(declaration.Identifier.GetLocation());
        RepositoryDeclaration declared = RepositoryDeclarations.Read(repository, context.Attributes[0]);
        string? invalid = RepositoryDeclarations.WhyInvalid(repository, declaration, declared);
        if (invalid is not null || declared is not { Entity: { } entity, ContextName: { } contextName, Contracts: [INamedTypeSymbol contract] })
        {
            diagnostics.Add(Diagnostics.CannotGenerate, Symbols.Named(repository), invalid ?? string.Empty);
            return new RepositoryAnalysis(RepositoryModels.Empty(repository), diagnostics.ToArray());
        }

        Compilation compilation = context.SemanticModel.Compilation;
        RepositoryScope scope = new(repository, entity, ColumnMaps.Read(repository), compilation, SavedColumns.Of(entity, compilation), diagnostics);
        RepositoryModel model = RepositoryChecks.Run(scope, declared, contract, contextName);
        return new RepositoryAnalysis(model, diagnostics.ToArray());
    }
}
