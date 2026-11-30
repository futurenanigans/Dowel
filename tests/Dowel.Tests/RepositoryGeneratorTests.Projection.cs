using System.Collections.Immutable;
using Dowel.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Dowel.Tests;

// Runs the generator over contract shapes: which constructor a projection builds the contract through, which
// [MapColumn] names count as contract members, and when the projection's diagnostics are reported and still generate.
public partial class RepositoryGeneratorTests
{
    private const string WidestAndEmptyConstructors = """
        public sealed class ItemContract
        {
            public ItemContract() { }
            public ItemContract(int id, string name) { Id = id; Name = name; }
            public int Id { get; }
            public string Name { get; } = "";
        }
        """;

    private const string PlainConstructorContract = """
        public sealed class ItemContract
        {
            public ItemContract(int id, string title) { Id = id; Title = title; }
            public int Id { get; }
            public string Title { get; }
        }
        """;

    private const string InitOnlyContract = "public sealed class ItemContract { public int Id { get; init; } public string Title { get; init; } = \"\"; }";

    private const string TitleMappedToName = "[MapColumn(\"Title\", nameof(Item.Name))] ";

    [Theory]
    [InlineData(WidestAndEmptyConstructors, "", "new global::ItemContract(entity.Id, entity.Name)")]
    [InlineData(PlainConstructorContract, TitleMappedToName, "new global::ItemContract(entity.Id, entity.Name)")]
    [InlineData(InitOnlyContract, TitleMappedToName, "new global::ItemContract() { Id = entity.Id, Title = entity.Name }")]
    public void ProjectionBuildsAPlainClassContractThroughItsWidestConstructorAndMappedMembers(string contract, string mapping, string expected)
    {
        string generated = Generated($"{Usings}{contract}\n{mapping}{Repository}");

        Assert.Contains(expected, generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("DWL002", "Title", "public sealed record ItemContract(int Id, string Title);", Head + " : IGetById<ItemContract, int>, IDeleteById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", "public sealed class ItemContract { private ItemContract() { } public int Id { get; init; } }", Repository)]
    public void ProjectionMismatchIsReportedWhenAnyGeneratedActionReadsTheContract(string expected, string reportedOn, string contract, string repository)
    {
        string source = $"{Usings}{contract}\n{repository}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(expected, diagnostic.Id);
        Assert.Equal(reportedOn, source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Theory]
    [InlineData(
        Usings + "public sealed record ItemContract(int Id, string Note);\n" + Repository,
        "new global::ItemContract(entity.Id, entity.Note!)")]
    [InlineData(
        Usings + Shop + "public sealed record OrderContract(int Id, string ReferrerName);\n[MapColumn(nameof(OrderContract.ReferrerName), \"Referrer.Name\")] " + OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, entity.Referrer!.Name)")]
    public void ProjectionWithOnlyAWarningStillGeneratesCodeThatCompilesWithoutACompilerWarning(string source, string expected)
    {
        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("DWL010", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(compiled => compiled.Severity >= DiagnosticSeverity.Warning));
        string generated = updated.SyntaxTrees.Last().ToString();
        Assert.Contains(expected, generated, StringComparison.Ordinal);
        Assert.Contains(".GetAsync(", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void NullableCollectionNavigationReadIntoAListLeavesNoCompilerWarning()
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}public sealed class Line {{ public int Id {{ get; set; }} public string Product {{ get; set; }} = \"\"; }}\n"
            + "public sealed class Basket { public int Id { get; set; } public List<Line>? Extra { get; set; } }\n"
            + "public sealed record LineDto(string Product);\npublic sealed record BasketContract(int Id, IReadOnlyList<LineDto> Extra);\n"
            + "[GeneratedRepository(typeof(Basket))] internal sealed partial class BasketRepository(DbContext context) : IGetById<BasketContract, int>;");

        Assert.Contains("Enumerable.Select(entity.Extra!, item1 => new global::LineDto(item1.Product))", generated, StringComparison.Ordinal);
    }
}
