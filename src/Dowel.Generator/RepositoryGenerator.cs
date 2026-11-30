using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Dowel.Generator.Analysis;
using Dowel.Generator.Definitions;
using Dowel.Generator.Emission;
using Dowel.Generator.Model;

namespace Dowel.Generator;

/// <summary>
/// Implements the storage action interfaces that a partial class marked <c>[GeneratedRepository]</c> lists and has not
/// implemented itself. The contract and the values types are matched to the entity at compile time, and the output
/// is plain EF Core code.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class RepositoryGenerator : IIncrementalGenerator
{
    /// <summary>The tracking name of the step that reads one repository class into its model and diagnostics.</summary>
    public const string RepositoryModelStep = "RepositoryModel";

    /// <summary>The tracking name of the step whose output decides whether a generated file is written again.</summary>
    public const string RepositorySourceStep = "RepositorySource";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<RepositoryAnalysis> analyses = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                KnownTypes.GeneratedRepositoryAttribute,
                static (node, _) => node is ClassDeclarationSyntax,
                static (attributed, _) => RepositoryAnalyzer.Read(attributed))
            .SelectMany(static (analysis, _) => analysis is null ? ImmutableArray<RepositoryAnalysis>.Empty : ImmutableArray.Create(analysis))
            .WithTrackingName(RepositoryModelStep);

        context.RegisterSourceOutput(analyses.Select(static (analysis, _) => analysis.Diagnostics), static (production, diagnostics) =>
        {
            foreach (DiagnosticInfo diagnostic in diagnostics)
            {
                production.ReportDiagnostic(diagnostic.ToDiagnostic());
            }
        });

        IncrementalValuesProvider<EquatableArray<DiagnosticInfo>> declarations = context.SyntaxProvider.ForAttributeWithMetadataName(
            KnownTypes.SetOnSaveAttribute,
            static (node, _) => node is CompilationUnitSyntax,
            static (attributed, _) => SavedColumns.Check(attributed.Attributes));

        context.RegisterSourceOutput(declarations, static (production, diagnostics) =>
        {
            foreach (DiagnosticInfo diagnostic in diagnostics)
            {
                production.ReportDiagnostic(diagnostic.ToDiagnostic());
            }
        });

        IncrementalValuesProvider<(RepositoryModel Model, string HintName)> sources = analyses
            .Where(static analysis => !analysis.HasError)
            .Select(static (analysis, _) => analysis.Model)
            .Collect()
            .SelectMany(static (models, _) => WithUniqueHintNames(models))
            .WithTrackingName(RepositorySourceStep);

        context.RegisterSourceOutput(sources, static (production, source) =>
        {
            production.AddSource(source.HintName, SourceText.From(RepositoryEmitter.Emit(source.Model), Encoding.UTF8));
        });
    }

    // The compiler compares hint names without case, so repositories whose names differ only by case cannot all use
    // their own. The first in ordinal order keeps its name and the rest are numbered, whatever order the syntax trees
    // arrive in.
    // test: {"project":"../../tests/Dowel.Tests/Dowel.Tests.csproj","framework":"net10.0","member":"M:Dowel.Tests.RepositoryGeneratorTests.RepositoriesWhoseNamesDifferOnlyByCaseEachGenerateTheirOwnFileWhateverTheirOrder(System.String,System.String)"}
    private static ImmutableArray<(RepositoryModel Model, string HintName)> WithUniqueHintNames(ImmutableArray<RepositoryModel> models)
    {
        return models
            .GroupBy(static model => model.HintName, StringComparer.OrdinalIgnoreCase)
            .SelectMany(static sameName => sameName
                .OrderBy(static model => model.HintName, StringComparer.Ordinal)
                .Select(static (model, index) => (model, index == 0 ? model.HintName : model.NumberedHintName(index + 1))))
            .ToImmutableArray();
    }
}
