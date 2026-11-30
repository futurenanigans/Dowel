using System.Collections.Immutable;
using System.Globalization;
using Dowel.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Dowel.Tests;

// Runs the generator over repository declarations it cannot generate, over the primary constructor it reads the
// DbContext from, and over the choice AddAsync makes between reading the saved row back and projecting it in memory.
public partial class RepositoryGeneratorTests
{
    private const string BadgeTypes = "public sealed record BadgeContract(int Id, string Name); public sealed record Draft(string Name); ";
    private const string BadgeHead = "[GeneratedRepository(typeof(Badge))] internal sealed partial class BadgeRepository(DbContext context)";
    private const string BadgeAdd = BadgeHead + " : IAdd<BadgeContract, Draft>;";

    private const string Audited = """
        public interface IAudited { DateTime CreatedAt { get; set; } string CreatedBy { get; set; } }
        public abstract class Stamped { public DateTime StampedAt { get; set; } }

        public sealed class Note : Stamped, IAudited
        {
            public int Id { get; set; }
            public string Text { get; set; } = "";
            public DateTime CreatedAt { get; set; }
            public string CreatedBy { get; set; } = "";
        }

        public sealed class Memo
        {
            public int Id { get; set; }
            public string Text { get; set; } = "";
            public DateTime CreatedAt { get; set; }
        }

        public sealed record NoteContract(int Id, string Text);
        public sealed record NoteDraft(string Text);
        public sealed record MemoDraft(string Text);
        [GeneratedRepository(typeof(Note))] internal sealed partial class NoteRepository(DbContext context) : IAdd<NoteContract, NoteDraft>;
        [GeneratedRepository(typeof(Memo))] internal sealed partial class MemoRepository(DbContext context) : IAdd<NoteContract, MemoDraft>;

        """;

    [Theory]
    [InlineData("[assembly: SetOnSave(typeof(IAudited))] [assembly: SetOnSave(typeof(Stamped))] [assembly: SetOnSave(typeof(Memo), nameof(Memo.CreatedAt))]", new string[0])]
    [InlineData("[assembly: SetOnSave(typeof(IAudited))] [assembly: SetOnSave(typeof(Stamped))]", new[] { "'MemoDraft' leaves required column 'CreatedAt'" })]
    [InlineData("[assembly: SetOnSave(typeof(IAudited), nameof(IAudited.CreatedAt))] [assembly: SetOnSave(typeof(Stamped))]", new[] { "'MemoDraft' leaves required column 'CreatedAt'", "'NoteDraft' leaves required column 'CreatedBy'" })]
    [InlineData("[assembly: SetOnSave(typeof(IAudited))]", new[] { "'MemoDraft' leaves required column 'CreatedAt'", "'NoteDraft' leaves required column 'StampedAt'" })]
    public void ColumnTheContextSetsOnSaveIsNotReportedForTheEntitiesThatAreTheNamedType(string declarations, string[] stillReported)
    {
        GeneratorDriverRunResult result = Run($"using System; using Dowel; using Microsoft.EntityFrameworkCore;\n{declarations}\n{Audited}");

        Assert.All(result.Diagnostics, diagnostic => Assert.Equal("DWL009", diagnostic.Id));
        const string start = "An insert of ";
        const string end = " at its default";
        IEnumerable<string> reported = result.Diagnostics
            .Select(diagnostic => diagnostic.GetMessage(CultureInfo.InvariantCulture))
            .Select(message => message[start.Length..message.IndexOf(end, StringComparison.Ordinal)]);
        Assert.Equal(stillReported, reported.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void SetOnSaveNamingAPropertyItsTypeLacksIsReportedOnceOnTheAttribute()
    {
        const string declaration = "SetOnSave(typeof(IAudited), nameof(IAudited.CreatedBy), \"Missing\")";
        string source = $"using System; using Dowel; using Microsoft.EntityFrameworkCore;\n[assembly: {declaration}] [assembly: SetOnSave(typeof(Stamped))] [assembly: SetOnSave(typeof(Memo))]\n{Audited}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics, candidate => candidate.Id == "DWL008");
        Assert.Equal(declaration, source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        Assert.Contains("'Missing', which is not a property of 'IAudited'", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        Head + " : IUpdateById<ItemContract, long, ItemValues, DateTimeOffset?>;",
        "IUpdateById asks for another key type than 'Id' has")]
    [InlineData(
        "public sealed class Plain { public int Id { get; set; } public string Name { get; set; } = \"\"; public int Count { get; set; } } "
            + "[GeneratedRepository(typeof(Plain))] internal sealed partial class ItemRepository(DbContext context) : IUpdateById<ItemContract, long, ItemValues, int>;",
        "IUpdateById asks for another key type than 'Id' has")]
    [InlineData(
        "[PrimaryKey(nameof(Pair.Id), nameof(Pair.Part))] public sealed class Pair { public int Id { get; set; } public int Part { get; set; } public string Name { get; set; } = \"\"; public int Count { get; set; } [ConcurrencyCheck] public int Revision { get; set; } } "
            + "[GeneratedRepository(typeof(Pair))] internal sealed partial class ItemRepository(DbContext context) : IUpdateById<ItemContract, int, ItemValues, int>;",
        "'Pair' has a composite key, which IUpdateById does not support")]
    [InlineData(
        "public sealed record KeylessValues(string Name); "
            + "[GeneratedRepository(typeof(Keyless))] internal sealed partial class ItemRepository(DbContext context) : IUpdateById<ItemContract, int, KeylessValues, int>;",
        "'Keyless' has no key the generator can see, which IUpdateById needs")]
    [InlineData(
        "[PrimaryKey(nameof(Shipment.OrderId), nameof(Shipment.Number))] public sealed class Shipment { public int OrderId { get; set; } public int Number { get; set; } public Customer Customer { get; set; } = null!; } "
            + "public sealed record ShipmentContract(CustomerContract Customer); public sealed record ShipmentValues(int OrderId, int Number); "
            + "[GeneratedRepository(typeof(Shipment))] internal sealed partial class ItemRepository(DbContext context) : IAdd<ShipmentContract, ShipmentValues>;",
        "'Shipment' has a composite key; implement AddAsync by hand")]
    [InlineData(
        "public sealed class Note { public string Text { get; set; } = \"\"; public Customer Customer { get; set; } = null!; } "
            + "public sealed record NoteContract(string Text, CustomerContract Customer); public sealed record NoteValues(string Text); "
            + "[GeneratedRepository(typeof(Note))] internal sealed partial class ItemRepository(DbContext context) : IAdd<NoteContract, NoteValues>;",
        "'Note' has no key the generator can see; implement AddAsync by hand")]
    [InlineData(
        "public sealed class Clock; [GeneratedRepository(typeof(Item))] internal sealed partial class ItemRepository(Clock clock) : IGetById<ItemContract, int>;",
        "its primary constructor takes no DbContext")]
    [InlineData(
        "public static class Outer { " + Repository + " }",
        "it is nested in another type")]
    [InlineData(
        "[GeneratedRepository(typeof(Item))] internal sealed partial class ItemRepository<T>(DbContext context) : IGetById<ItemContract, int>;",
        "it is generic")]
    [InlineData(
        "[GeneratedRepository(null)] internal sealed partial class ItemRepository(DbContext context) : IGetById<ItemContract, int>;",
        "its attribute names no entity type")]
    [InlineData(
        "public sealed record OtherContract(int Id); " + Head + " : IGetById<ItemContract, int>, IDeleteById<OtherContract, int>;",
        "its actions must all return the same contract class")]
    public void UnsupportedDeclarationIsReportedOnTheClassWithItsReason(string declarations, string reason)
    {
        string source = $"{Usings}{Shop}{Contract}\n{declarations}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics, candidate => candidate.Id == "DWL001");
        Assert.Equal("ItemRepository", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        Assert.Contains(reason, diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        "public sealed class Badge { public int Id { get; set; } public required string Name { get; set; } public required string Code { get; set; } } "
            + BadgeTypes + "[NotWritten(nameof(Badge.Code))] " + BadgeAdd,
        "an insert of 'Draft' does not set required member 'Badge.Code'")]
    [InlineData(
        "public sealed class Badge { public int Id { get; set; } public required string Name { get; set; } public required string Code { get; set; } } "
            + BadgeTypes + BadgeAdd,
        "an insert of 'Draft' does not set required member 'Badge.Code'")]
    [InlineData(
        "public class Tagged { public required string Code; } public sealed class Badge : Tagged { public int Id { get; set; } public string Name { get; set; } = \"\"; } "
            + BadgeTypes + BadgeAdd,
        "an insert of 'Draft' does not set required member 'Badge.Code'")]
    [InlineData(
        "public sealed class Badge { public int Id { get; set; } public required int? ExternalId { get; set; } public string Name { get; set; } = \"\"; } "
            + BadgeTypes + "[AlternateKey(nameof(Badge.ExternalId))] " + BadgeHead + " : IAdd<BadgeContract, Draft>, IUpsertByAlternateKey<BadgeContract, int, Draft>;",
        "an insert of 'Draft' does not set required member 'Badge.ExternalId'")]
    [InlineData(
        "public sealed class Badge(string name) { public int Id { get; set; } public string Name { get; set; } = name; } " + BadgeTypes + BadgeAdd,
        "'Badge' has no parameterless constructor 'BadgeRepository' can call")]
    [InlineData(
        "public sealed class Badge { private Badge() { } public Badge(string name) { Name = name; } public int Id { get; set; } public string Name { get; set; } = \"\"; } "
            + BadgeTypes + BadgeAdd,
        "'Badge' has no parameterless constructor 'BadgeRepository' can call")]
    [InlineData(
        "public abstract class Badge { public int Id { get; set; } public string Name { get; set; } = \"\"; } " + BadgeTypes + BadgeAdd,
        "'Badge' is abstract")]
    [InlineData(
        "public abstract class Badge { public int Id { get; set; } public int? ExternalId { get; set; } public string Name { get; set; } = \"\"; } "
            + BadgeTypes + "[AlternateKey(nameof(Badge.ExternalId))] " + BadgeHead + " : IUpsertByAlternateKey<BadgeContract, int, Draft>;",
        "'Badge' is abstract")]
    public void EntityAnInsertCannotConstructIsTheOnlyDiagnosticAndStopsGeneration(string declarations, string reason)
    {
        string source = $"{Usings}{declarations}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DWL001", diagnostic.Id);
        Assert.Equal("BadgeRepository", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        Assert.Contains(reason, diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Contains("by hand", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(result.GeneratedTrees);
    }

    [Theory]
    [InlineData(
        "public sealed class Badge { public int Id { get; set; } public required string Name { get; set; } } " + BadgeTypes + BadgeAdd,
        "new() { Name = values.Name }")]
    [InlineData(
        "public sealed class Badge { [System.Diagnostics.CodeAnalysis.SetsRequiredMembers] public Badge() { Name = \"\"; Code = \"\"; } "
            + "public int Id { get; set; } public required string Name { get; set; } public required string Code { get; set; } } "
            + BadgeTypes + "[NotWritten(nameof(Badge.Code))] " + BadgeAdd,
        "new() { Name = values.Name }")]
    [InlineData(
        "public sealed class Badge { public int Id { get; set; } public required int? ExternalId { get; set; } public required string Name { get; set; } } "
            + BadgeTypes + "[AlternateKey(nameof(Badge.ExternalId))] " + BadgeHead + " : IUpsertByAlternateKey<BadgeContract, int, Draft>;",
        "new() { Name = values.Name, ExternalId = key }")]
    [InlineData(
        "public sealed class Badge(string name = \"\") { public int Id { get; set; } public string Name { get; set; } = name; } " + BadgeTypes + BadgeAdd,
        "new() { Name = values.Name }")]
    public void InsertThatSetsEveryRequiredMemberOfAnEntityItCanConstructCompiles(string declarations, string expected)
    {
        string generated = GeneratedAndCompiled($"{Usings}{declarations}");

        Assert.Contains(expected, generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public abstract class Badge { public int Id { get; set; } public string Name { get; set; } = \"\"; }")]
    [InlineData("public sealed class Badge(string name) { public int Id { get; set; } public string Name { get; set; } = name; }")]
    [InlineData("public sealed class Badge { public int Id { get; set; } public required string Name { get; set; } public required string Code { get; set; } }")]
    public void RepositoryThatInsertsNothingIsGeneratedForAnEntityAnInsertCouldNotConstruct(string entity)
    {
        string generated = GeneratedAndCompiled($"{Usings}{entity} {BadgeTypes}{BadgeHead} : IGetById<BadgeContract, int>, IDeleteById<BadgeContract, int>;");

        Assert.Contains("Set<global::Badge>()", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        "public sealed record OrderContract(int Id, CustomerContract Customer, IReadOnlyList<LineContract> Lines); public sealed record OrderValues(int CustomerId);",
        OrderHead + " : IAdd<OrderContract, OrderValues>;")]
    [InlineData(
        "public sealed record OrderContract(int Id, string CustomerName, int CustomerRank); public sealed record OrderValues(int CustomerId);",
        "[MapColumn(nameof(OrderContract.CustomerName), \"Customer.Name\")] [MapColumn(nameof(OrderContract.CustomerRank), \"Customer.Rank\")] " + OrderHead + " : IAdd<OrderContract, OrderValues>;")]
    public void AddReadsTheSavedRowBackWhenTheContractReadsNavigations(string contract, string repository)
    {
        string generated = GeneratedAndCompiled($"{Usings}{Shop}{contract}\n{repository}");

        Assert.Contains("saved => saved.Id.Equals(entity.Id)", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("s_toContract", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Contract, Head + " : IAdd<ItemContract, ItemValues>;")]
    [InlineData(
        "public sealed record KeylessContract(string Name); public sealed record KeylessValues(string Name);",
        "[GeneratedRepository(typeof(Keyless))] internal sealed partial class KeylessRepository(DbContext context) : IAdd<KeylessContract, KeylessValues>;")]
    public void AddProjectsTheSavedEntityInMemoryWhenTheContractReadsOnlyColumns(string contract, string repository)
    {
        string generated = GeneratedAndCompiled($"{Usings}{contract}\n{repository}");

        Assert.Contains("return s_toContract(entity);", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("saved =>", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void DbContextIsFoundAmongOtherPrimaryConstructorParameters()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}
            public sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options);
            public sealed class Clock;

            [GeneratedRepository(typeof(Item))]
            internal sealed partial class ItemRepository(Clock clock, ShopContext db) : IGetById<ItemContract, int>
            {
                internal Clock Time => clock;
            }
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("db.Set<global::Item>()", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void RepositoryInANamespaceNamedWithAKeywordGeneratesItsFileUnderTheUnescapedName()
    {
        string source = $"{Usings}{Contract}\nnamespace app.@internal {{ {Repository} }}";

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        GeneratedSourceResult generated = Assert.Single(driver.GetRunResult().Results[0].GeneratedSources);
        Assert.Equal("app.internal.ItemRepository.g.cs", generated.HintName);
    }

    [Theory]
    [InlineData("ItemRepository", "Itemrepository")]
    [InlineData("Itemrepository", "ItemRepository")]
    public void RepositoriesWhoseNamesDifferOnlyByCaseEachGenerateTheirOwnFileWhateverTheirOrder(string first, string second)
    {
        string source = $"{Usings}{Contract}\n"
            + Repository.Replace("ItemRepository", first, StringComparison.Ordinal) + "\n"
            + Repository.Replace("ItemRepository", second, StringComparison.Ordinal);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        string[] expected = ["ItemRepository.g.cs", "Itemrepository.2.g.cs"];
        Assert.Equal(expected, driver.GetRunResult().Results[0].GeneratedSources.Select(generated => generated.HintName).Order(StringComparer.Ordinal));
    }
}
