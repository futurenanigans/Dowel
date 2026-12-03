using System.Collections.Immutable;
using Dowel.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Dowel.Tests;

// Runs the generator over source text and reads what it reports and writes.
public partial class RepositoryGeneratorTests
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.ComponentModel.DataAnnotations.Schema;
        using System.Linq;
        using System.Threading;
        using System.Threading.Tasks;
        using Dowel;
        using Microsoft.EntityFrameworkCore;

        public sealed class Item
        {
            public int Id { get; set; }
            public int? ExternalId { get; set; }
            public string Name { get; set; } = "";
            public int Count { get; set; }
            public string? Note { get; set; }
            [ConcurrencyCheck] public DateTimeOffset? ChangedAt { get; set; }
        }

        public sealed class Keyless
        {
            public string Name { get; set; } = "";
        }

        public sealed record ItemValues(string Name, int Count);

        """;

    private const string Shop = """
        public sealed class Customer
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public int Rank { get; set; }
            public List<Order> Orders { get; set; } = [];
        }

        public sealed class Order
        {
            public int Id { get; set; }
            public int CustomerId { get; set; }
            public Customer Customer { get; set; } = null!;
            public int? ReferrerId { get; set; }
            public Customer? Referrer { get; set; }
            public List<OrderLine> Lines { get; set; } = [];
        }

        public sealed class OrderLine
        {
            public int Id { get; set; }
            public int OrderId { get; set; }
            public string Product { get; set; } = "";
        }

        public sealed record CustomerContract(string Name);
        public sealed record LineContract(string Product);

        """;

    private const string Tickets = """
        public enum Status { Open, Closed }

        public sealed class Ticket
        {
            public int Id { get; set; }
            public Guid ExternalId { get; set; }
            public string Title { get; set; } = "";
            public int Priority { get; set; }
            public Status Status { get; set; }
            public string? Note { get; set; }
            public int? Points { get; set; }
            [NotMapped] public int Cached { get; set; }
            [DatabaseGenerated(DatabaseGeneratedOption.Computed)] public DateTime Created { get; set; }
            [ConcurrencyCheck] public int Revision { get; set; }
        }

        public sealed record TicketContract(int Id, string Title);

        """;

    private const string TicketHead = "[GeneratedRepository(typeof(Ticket))] internal sealed partial class TicketRepository(DbContext context)";
    private const string TicketAdd = "[NotWritten(nameof(Ticket.ExternalId))] " + TicketHead + " : IAdd<TicketContract, Draft>;";
    private const string OrderHead ="[GeneratedRepository(typeof(Order))] internal sealed partial class OrderRepository(DbContext context)";
    private const string Contract = "public sealed record ItemContract(int Id, string Name, int Count);";
    private const string Head = "[GeneratedRepository(typeof(Item))] internal sealed partial class ItemRepository(DbContext context)";
    private const string Repository = Head + " : IGetById<ItemContract, int>;";
    private const string GuardedHead = "[AlternateKey(nameof(Guarded.ExternalId))] [GeneratedRepository(typeof(Guarded))] internal sealed partial class GuardedRepository(DbContext context)";
    private const string PlainStruct = "public readonly struct Code { public int V { get; init; } }";
    private const string StructComparedWithInt = "public readonly struct Code { public int V { get; init; } "
        + "public static bool operator ==(Code left, int right) => left.V == right; public static bool operator !=(Code left, int right) => left.V != right; "
        + "public override bool Equals(object? obj) => obj is Code other && other.V == V; public override int GetHashCode() => V; }";
    private const string StampHead = "[GeneratedRepository(typeof(Stamp))] internal sealed partial class StampRepository(DbContext context)";

    private static readonly CSharpParseOptions s_parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);

    private static readonly ImmutableDictionary<string, ReportDiagnostic> s_sdkDefaultNoWarn = ImmutableDictionary.CreateRange(
        [
            KeyValuePair.Create("CS1701", ReportDiagnostic.Suppress),
            KeyValuePair.Create("CS1702", ReportDiagnostic.Suppress),
        ]);

    [Theory]
    [InlineData("DWL001", "ItemRepository", Contract, "[GeneratedRepository(typeof(Item))] internal sealed class ItemRepository(DbContext context) : IGetById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "[GeneratedRepository(typeof(Item))] internal sealed partial class ItemRepository : IGetById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + ";")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + " : IGetById<ItemContract, long>;")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + " : IExistsById<ItemContract, long>;")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + " : IGetByIds<ItemContract, long>;")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + " : IGetByAlternateKey<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + " : IDeleteByAlternateKey<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "[AlternateKey(nameof(Item.Name))] " + Head + " : IDeleteByAlternateKey<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "[GeneratedRepository(typeof(Keyless))] internal sealed partial class ItemRepository(DbContext context) : IDeleteById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "[GeneratedRepository(typeof(Keyless))] internal sealed partial class ItemRepository(DbContext context) : IExistsById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "public sealed class Plain { public int Id { get; set; } public string Name { get; set; } = \"\"; public int Count { get; set; } } [GeneratedRepository(typeof(Plain))] internal sealed partial class ItemRepository(DbContext context) : IUpdateById<ItemContract, int, ItemValues, DateTimeOffset?>;")]
    [InlineData("DWL001", "ItemRepository", Contract, Head + " : IUpdateById<ItemContract, int, ItemValues, DateTimeOffset>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "[PrimaryKey(nameof(Pair.Id), nameof(Pair.Count))] public sealed class Pair { public int Id { get; set; } public int Count { get; set; } } [GeneratedRepository(typeof(Pair))] internal sealed partial class ItemRepository(DbContext context) : IDeleteById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", Contract, "[PrimaryKey(\"Number\")] public sealed class Plain { public int Id { get; set; } } [GeneratedRepository(typeof(Plain))] internal sealed partial class ItemRepository(DbContext context) : IDeleteById<ItemContract, int>;")]
    [InlineData("DWL001", "ItemRepository", "public sealed class ItemContract { public int Id { get; } }", Repository)]
    [InlineData("DWL002", "Title", "public sealed record ItemContract(int Id, string Title);", Repository)]
    [InlineData("DWL002", "Title", "public sealed class ItemContract { public int Id { get; init; } public string Title { get; set; } = \"\"; }", Repository)]
    [InlineData("DWL010", "Note", "public sealed record ItemContract(int Id, string Note);", Repository)]
    [InlineData("DWL003", "Name", "public sealed record ItemContract(int Id, int Name);", Repository)]
    [InlineData("DWL004", "Label", Contract, "public sealed record ItemLabel(string Name, int Count, string Label); [AlternateKey(nameof(Item.ExternalId))] " + Head + " : IUpsertByAlternateKey<ItemContract, int, ItemLabel>;")]
    [InlineData("DWL004", "Count", Contract, "public sealed record ItemPatch(Optional<string> Count); " + Head + " : IUpdateById<ItemContract, int, ItemPatch, DateTimeOffset?>;")]
    [InlineData("DWL017", "Name", Contract, "public sealed record ItemDraft(string? Name, int Count); " + Head + " : IAdd<ItemContract, ItemDraft>;")]
    [InlineData("DWL017", "Name", Contract, "public sealed record ItemPatch(Optional<string?> Name); " + Head + " : IUpdateById<ItemContract, int, ItemPatch, DateTimeOffset?>;")]
    [InlineData(
        "DWL016",
        "IDraft",
        Contract,
        "public interface INamed { string Name { get; } } public interface ILabelled { string Name { get; } } public interface IDraft : INamed, ILabelled { int Count { get; } } "
            + Head + " : IUpdateById<ItemContract, int, IDraft, DateTimeOffset?>;")]
    [InlineData("DWL011", "Count", Contract, "public sealed record ItemDraft(string Name, Optional<int> Count); " + Head + " : IAdd<ItemContract, ItemDraft>;")]
    [InlineData("DWL011", "Count", Contract, "public sealed record ItemDraft(string Name, Optional<int> Count); [AlternateKey(nameof(Item.ExternalId))] " + Head + " : IUpsertByAlternateKey<ItemContract, int, ItemDraft>;")]
    [InlineData("DWL008", "MapColumn(\"Title\", nameof(Item.Name))", Contract, "[MapColumn(\"Title\", nameof(Item.Name))] " + Repository)]
    [InlineData("DWL008", "AlternateKey(\"Missing\")", Contract, "[AlternateKey(\"Missing\")] " + Repository)]
    [InlineData("DWL008", "NotWritten(\"Missing\")", Contract, "[NotWritten(\"Missing\")] " + Repository)]
    [InlineData("DWL008", "GeneratedRepository(typeof(Item), Key = \"Missing\")", Contract, "[GeneratedRepository(typeof(Item), Key = \"Missing\")] internal sealed partial class ItemRepository(DbContext context) : IGetById<ItemContract, int>;")]
    [InlineData("DWL008", "GeneratedRepository(typeof(Item), Version = \"Missing\")", Contract, "[GeneratedRepository(typeof(Item), Version = \"Missing\")] internal sealed partial class ItemRepository(DbContext context) : IGetById<ItemContract, int>;")]
    [InlineData("DWL008", "GenerateFilter(null!)", Contract, "[GenerateFilter(null!)] " + Repository)]
    [InlineData("DWL015", "Projection", Contract, Head + " : IGetById<ItemContract, int> { private static int Projection => 0; }")]
    [InlineData("DWL015", "s_toContract", Contract, Head + " : IGetById<ItemContract, int> { private static readonly int s_toContract = 0; }")]
    [InlineData("DWL015", "Register", Contract, Head + " : IGetById<ItemContract, int> { public static void Register() { } }")]
    [InlineData("DWL015", "ToPageAsync", Contract, Head + " : IGetById<ItemContract, int> { private static void ToPageAsync() { } }")]
    [InlineData("DWL015", "ApplyFilter", Contract, Head + " : IGetById<ItemContract, int> { private static void ApplyFilter() { } }")]
    [InlineData("DWL015", "ApplySort", Contract, Head + " : IGetById<ItemContract, int> { private static void ApplySort() { } }")]
    [InlineData("DWL015", "VerifyModel", Contract, Head + " : IGetById<ItemContract, int> { internal static void VerifyModel() { } }")]
    [InlineData("DWL015", "Rows", Contract, Head + " : IGetById<ItemContract, int> { private IQueryable<Item> Rows() => context.Set<Item>(); }")]
    [InlineData("DWL015", "ShapeQuery", Contract, Head + " : IGetById<ItemContract, int> { private void ShapeQuery(ref IQueryable<Item> query) { } }")]
    public void MismatchIsReportedOnTheDeclarationThatCausedIt(string expected, string reportedOn, string contract, string repository)
    {
        string source = $"{Usings}{contract}\n{repository}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(expected, diagnostic.Id);
        Assert.Equal(reportedOn, source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Theory]
    [InlineData("DWL003", "Referrer", "public sealed record OrderContract(int Id, CustomerContract Referrer);", OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL002", "Title", "public sealed record OrderContract(int Id, CustomerCard Customer); public sealed record CustomerCard(string Title);", OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL010", "ReferrerName", "public sealed record OrderContract(int Id, string ReferrerName);", "[MapColumn(nameof(OrderContract.ReferrerName), \"Referrer.Name\")] " + OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL003", "ReferrerRank", "public sealed record OrderContract(int Id, int ReferrerRank);", "[MapColumn(nameof(OrderContract.ReferrerRank), \"Referrer.Rank\")] " + OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL003", "Lines", "public sealed record OrderContract(int Id, HashSet<LineContract> Lines);", OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL008", "MapColumn(nameof(OrderContract.CustomerName), \"Customer.Nme\")", "public sealed record OrderContract(int Id, string CustomerName);", "[MapColumn(nameof(OrderContract.CustomerName), \"Customer.Nme\")] " + OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL008", "MapColumn(nameof(OrderContract.LineProduct), \"Lines.Product\")", "public sealed record OrderContract(int Id, string LineProduct);", "[MapColumn(nameof(OrderContract.LineProduct), \"Lines.Product\")] " + OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL001", "OrderRepository", "public sealed record OrderContract(int Id, CustomerOrders Customer); public sealed record CustomerOrders(string Name, List<OrderContract> Orders);", OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData("DWL003", "Customer", "public sealed record OrderContract(int Id, Version Customer);", OrderHead + " : IGetById<OrderContract, int>;")]
    [InlineData(
        "DWL003",
        "RegionCode",
        "public sealed class Region { public int Id { get; set; } public int Code { get; set; } } public sealed class Branch { public int Id { get; set; } public Region? Region { get; set; } } public sealed class Parcel { public int Id { get; set; } public Branch? Branch { get; set; } } public sealed record ParcelContract(int Id, int RegionCode);",
        "[MapColumn(nameof(ParcelContract.RegionCode), \"Branch.Region.Code\")] [GeneratedRepository(typeof(Parcel))] internal sealed partial class ParcelRepository(DbContext context) : IGetById<ParcelContract, int>;")]
    [InlineData("DWL001", "ShipmentRepository", "[PrimaryKey(nameof(Shipment.OrderId), nameof(Shipment.Number))] public sealed class Shipment { public int OrderId { get; set; } public int Number { get; set; } public Customer Customer { get; set; } = null!; } public sealed record ShipmentContract(CustomerContract Customer); public sealed record ShipmentValues(int OrderId, int Number);", "[GeneratedRepository(typeof(Shipment))] internal sealed partial class ShipmentRepository(DbContext context) : IAdd<ShipmentContract, ShipmentValues>;")]
    public void NavigationMismatchIsReportedOnTheDeclarationThatCausedIt(string expected, string reportedOn, string contract, string repository)
    {
        string source = $"{Usings}{Shop}{contract}\n{repository}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(expected, diagnostic.Id);
        Assert.Equal(reportedOn, source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Fact]
    public void PathMappedForAContractMemberCannotBeWrittenByAValuesTypeOfTheSameName()
    {
        string source = $"{Usings}{Shop}public sealed record OrderContract(int Id, string CustomerName);\n"
            + "[MapColumn(nameof(OrderContract.CustomerName), \"Customer.Name\")] " + OrderHead + " : IAdd<OrderContract, OrderValues>;\n"
            + "public sealed record OrderValues(int CustomerId, string CustomerName);";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DWL004", diagnostic.Id);
        Assert.True(diagnostic.Location.SourceSpan.Start > source.IndexOf("record OrderValues", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("private set", "IUpdateById<GuardedContract, int, GuardedValues, int>")]
    [InlineData("private set", "IAdd<GuardedContract, GuardedValues>")]
    [InlineData("protected set", "IUpdateById<GuardedContract, int, GuardedValues, int>")]
    [InlineData("init", "IUpdateById<GuardedContract, int, GuardedValues, int>")]
    [InlineData("init", "IUpsertByAlternateKey<GuardedContract, int, GuardedValues>")]
    [InlineData("init", "IAdd<GuardedContract, GuardedValues>, IUpdateById<GuardedContract, int, GuardedValues, int>")]
    public void ColumnTheGeneratedWriteCannotAssignIsReportedOnTheValueWrittenToIt(string setter, string actions)
    {
        string source = $"{Usings}{Guarded(setter)}\n{GuardedHead} : {actions};";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DWL004", diagnostic.Id);
        Assert.Equal("Note", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        Assert.True(diagnostic.Location.SourceSpan.Start > source.IndexOf("record GuardedValues", StringComparison.Ordinal));
    }

    [Fact]
    public void InitOnlyColumnIsWrittenByAValuesTypeThatOnlyAnAddTakes()
    {
        string generated = GeneratedAndCompiled($"{Usings}{Guarded("init")}\n{GuardedHead} : IAdd<GuardedContract, GuardedValues>;");

        Assert.Contains("new() { Note = values.Note }", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public sealed record Draft(string Title, Status Status);", TicketAdd, "Priority")]
    [InlineData("public sealed record Draft(int Priority, Status Status);", TicketAdd, "Title")]
    [InlineData("public sealed record Draft(string Title, int Priority);", TicketAdd, "Status")]
    [InlineData(
        "public sealed record Draft(string Title, int Priority, Status Status);",
        "[AlternateKey(nameof(Ticket.ExternalId))] " + TicketHead + " : IAdd<TicketContract, Draft>, IUpsertByAlternateKey<TicketContract, Guid, Draft>;",
        "ExternalId")]
    [InlineData(
        "public sealed class Code { [Key] public string Value { get; set; } = \"\"; public string Label { get; set; } = \"\"; } public sealed record CodeContract(string Value, string Label); public sealed record Draft(string Label);",
        "[GeneratedRepository(typeof(Code))] internal sealed partial class CodeRepository(DbContext context) : IAdd<CodeContract, Draft>;",
        "Value")]
    [InlineData(
        "public sealed class Manual { [DatabaseGenerated(DatabaseGeneratedOption.None)] public int Id { get; set; } public string Label { get; set; } = \"\"; } public sealed record ManualContract(int Id, string Label); public sealed record Draft(string Label);",
        "[GeneratedRepository(typeof(Manual))] internal sealed partial class ManualRepository(DbContext context) : IAdd<ManualContract, Draft>;",
        "Id")]
    [InlineData(
        "public sealed class Tag { public int Id { get; set; } [Required] public string? Label { get; set; } public int Weight { get; set; } } public sealed record TagContract(int Id, int Weight); public sealed record Draft(int Weight);",
        "[GeneratedRepository(typeof(Tag))] internal sealed partial class TagRepository(DbContext context) : IAdd<TagContract, Draft>;",
        "Label")]
    [InlineData(
        "#nullable disable\npublic sealed class Legacy { public int Id { get; set; } public string Label { get; set; } public int Weight { get; set; } public Nullable<int> Rank { get; set; } }\n#nullable restore\npublic sealed record LegacyContract(int Id, string Label); public sealed record Draft(string Label);",
        "[GeneratedRepository(typeof(Legacy))] internal sealed partial class LegacyRepository(DbContext context) : IAdd<LegacyContract, Draft>;",
        "Weight")]
    public void RequiredColumnAnInsertLeavesAtItsDefaultIsReportedOnTheValuesType(string values, string repository, string column)
    {
        string source = $"{Usings}{Tickets}{values}\n{repository}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DWL009", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("Draft", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
        Assert.Contains($"'{column}'", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("public sealed record Draft(string Title, int Priority, Status Status);", TicketAdd)]
    [InlineData("public sealed record Draft(string Title, int Priority, Status Status);", "[AlternateKey(nameof(Ticket.ExternalId))] " + TicketHead + " : IUpsertByAlternateKey<TicketContract, Guid, Draft>;")]
    [InlineData("public sealed record Draft(string Title);", TicketHead + " : IUpdateById<TicketContract, int, Draft, int>;")]
    [InlineData(
        "public sealed class Flag { public byte Id { get; set; } public string Label { get; set; } = \"\"; } public sealed record FlagContract(byte Id, string Label); public sealed record Draft(string Label);",
        "[GeneratedRepository(typeof(Flag))] internal sealed partial class FlagRepository(DbContext context) : IAdd<FlagContract, Draft>;")]
    [InlineData(
        "public sealed class Shelf { public short Id { get; set; } public string Label { get; set; } = \"\"; } public sealed record ShelfContract(short Id, string Label); public sealed record Draft(string Label);",
        "[GeneratedRepository(typeof(Shelf))] internal sealed partial class ShelfRepository(DbContext context) : IAdd<ShelfContract, Draft>;")]
    public void ColumnsTheDatabaseOrTheKeyFillsAndColumnsAnUpdateLeavesAloneAreNotReported(string values, string repository)
    {
        Generated($"{Usings}{Tickets}{values}\n{repository}");
    }

    [Fact]
    public void NullableColumnReadIntoAMemberOutsideANullableContextIsNotReported()
    {
        Generated($"{Usings}#nullable disable\npublic sealed record ItemContract(int Id, string Note);\n#nullable restore\n{Repository}");
    }

    [Theory]
    [InlineData(
        "public sealed class ItemContract { public int Id { get; init; } public string Name { get; init; } = \"\"; public int Count { get; set; } }",
        Head + " : IGetById<ItemContract, int>;",
        "new global::ItemContract() { Id = entity.Id, Name = entity.Name, Count = entity.Count }")]
    [InlineData(
        "public sealed record ItemContract(int Id, string Name) { public int Count { get; init; } }",
        Head + " : IGetById<ItemContract, int>;",
        "new global::ItemContract(entity.Id, entity.Name) { Count = entity.Count }")]
    [InlineData(
        "public sealed record OrderContract(int Id, CustomerContract Customer);",
        OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, new global::CustomerContract(entity.Customer.Name))")]
    [InlineData(
        "public sealed record OrderContract(int Id, CustomerContract? Referrer);",
        OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, (entity.Referrer == null ? null : new global::CustomerContract(entity.Referrer.Name)))")]
    [InlineData(
        "public sealed record OrderContract(int Id, IReadOnlyList<LineContract> Lines);",
        OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, global::System.Linq.Enumerable.ToList(global::System.Linq.Enumerable.Select(entity.Lines, item1 => new global::LineContract(item1.Product))))")]
    [InlineData(
        "public sealed record OrderContract(int Id, LineContract[] Lines);",
        OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, global::System.Linq.Enumerable.ToArray(global::System.Linq.Enumerable.Select(entity.Lines, item1 => new global::LineContract(item1.Product))))")]
    [InlineData(
        "public sealed record OrderSummary(int Id, List<LineContract> Lines); public sealed record CustomerHistory(string Name, List<OrderSummary> Orders);",
        "[GeneratedRepository(typeof(Customer))] internal sealed partial class CustomerRepository(DbContext context) : IGetById<CustomerHistory, int>;",
        "global::System.Linq.Enumerable.Select(entity.Orders, item1 => new global::OrderSummary(item1.Id, global::System.Linq.Enumerable.ToList(global::System.Linq.Enumerable.Select(item1.Lines, item2 => new global::LineContract(item2.Product)))))")]
    [InlineData(
        "public sealed record OrderContract(int Id, string CustomerName);",
        "[MapColumn(nameof(OrderContract.CustomerName), \"Customer.Name\")] " + OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, entity.Customer.Name)")]
    [InlineData(
        "public sealed record CustomerSummary(string Name, int Rank); public sealed record OrderContract(int Id, int Rank, CustomerSummary Customer);",
        "[MapColumn(nameof(OrderContract.Rank), nameof(Order.CustomerId))] " + OrderHead + " : IGetById<OrderContract, int>;",
        "new global::OrderContract(entity.Id, entity.CustomerId, new global::CustomerSummary(entity.Customer.Name, entity.Customer.Rank))")]
    public void ProjectionReadsEachMemberThroughItsConstructorInitializerOrNavigation(string contract, string repository, string expected)
    {
        string source = $"{Usings}{Shop}{contract}\n{repository}";
        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        Assert.Contains(expected, updated.SyntaxTrees.Last().ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void EditThatOnlyMovesADiagnosticReusesTheGeneratedCode()
    {
        const string Warned = "public sealed record ItemContract(int Id, string Note);";
        CSharpCompilation compilation = Compile($"{Usings}{Warned}\n{Repository}");
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new RepositoryGenerator().AsSourceGenerator()],
            parseOptions: s_parseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGenerators(compilation, TestContext.Current.CancellationToken);
        Diagnostic before = Assert.Single(driver.GetRunResult().Diagnostics);
        SyntaxTree moved = CSharpSyntaxTree.ParseText($"{Usings}\n\n\n{Warned}\n{Repository}", s_parseOptions, cancellationToken: TestContext.Current.CancellationToken);
        driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), moved), TestContext.Current.CancellationToken);

        GeneratorRunResult result = driver.GetRunResult().Results[0];
        Diagnostic after = Assert.Single(result.Diagnostics);
        Assert.Equal("DWL010", after.Id);
        Assert.Equal(before.Location.GetLineSpan().StartLinePosition.Line + 3, after.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Single(result.GeneratedSources);
        IncrementalGeneratorRunStep step = Assert.Single(result.TrackedSteps[RepositoryGenerator.RepositorySourceStep]);
        Assert.All(step.Outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    [Fact]
    public void NullableAnnotationsOnTheContractAndValuesTypeArgumentsStillGenerateCode()
    {
        string source = $"{Usings}{Contract}\n{Head} : IAdd<ItemContract?, ItemValues?>, IUpdateById<ItemContract, int, ItemValues, DateTimeOffset?>;";

        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void ValuesTypesThatDifferOnlyInANestedNullableAnnotationEachGenerateTheirWrite()
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Contract}\npublic sealed record Tagged<T>(string Name, int Count);\n"
            + "[AlternateKey(nameof(Item.ExternalId))] " + Head + " : IAdd<ItemContract, Tagged<string>>, IUpsertByAlternateKey<ItemContract, int, Tagged<string?>>;");

        Assert.Contains("global::Tagged<string> values", generated, StringComparison.Ordinal);
        Assert.Contains("global::Tagged<string?> values", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void RepositoryWithAnErrorGeneratesNoCode()
    {
        GeneratorDriverRunResult result = Run($"{Usings}public sealed record ItemContract(int Id, string Title);\n{Repository}");

        Assert.Empty(result.GeneratedTrees);
    }

    [Fact]
    public void EveryActionCompilesBesideHandWrittenMembersInTheSameClass()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}
            public interface IItemsByName
            {
                Task<ItemContract?> GetByNameAsync(string name, CancellationToken cancellationToken);
            }

            [GeneratedRepository(typeof(Item))]
            [AlternateKey(nameof(Item.ExternalId))]
            internal sealed partial class ItemRepository(DbContext context) :
                IGetById<ItemContract, int>,
                IGetByIds<ItemContract, int>,
                IExistsById<ItemContract, int>,
                IGetByAlternateKey<ItemContract, int>,
                IGetPage<ItemContract>,
                IAdd<ItemContract, ItemValues>,
                IUpdateById<ItemContract, int, ItemValues, DateTimeOffset?>,
                IDeleteById<ItemContract, int>,
                IUpsertByAlternateKey<ItemContract, int, ItemValues>,
                IDeleteByAlternateKey<ItemContract, int>,
                IItemsByName
            {
                public Task<ItemContract?> GetByNameAsync(string name, CancellationToken cancellationToken)
                {
                    return context.Set<Item>().Where(item => item.Name == name).Select(Projection).FirstOrDefaultAsync(cancellationToken);
                }

                Task<bool> IDeleteById<ItemContract, int>.DeleteAsync(int id, CancellationToken cancellationToken)
                {
                    return Task.FromResult(false);
                }
            }
            """;

        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning));
    }

    [Fact]
    public void ConsumerTypesNamedLikeFrameworkTypesDoNotChangeWhatTheGeneratedCodeMeans()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}

            namespace Shop
            {
                public sealed class Task;
                public sealed class Expression<T>;
                public sealed class List<T>;
                public sealed class Queryable;

                [GeneratedRepository(typeof(Item))]
                [AlternateKey(nameof(Item.ExternalId))]
                internal sealed partial class ItemRepository(DbContext context) :
                    IGetById<ItemContract, int>,
                    IExistsById<ItemContract, int>,
                    IGetPage<ItemContract>,
                    IAdd<ItemContract, ItemValues>,
                    IUpdateById<ItemContract, int, ItemValues, DateTimeOffset?>,
                    IDeleteById<ItemContract, int>,
                    IUpsertByAlternateKey<ItemContract, int, ItemValues>,
                    IDeleteByAlternateKey<ItemContract, int>;
            }
            """;

        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning));
    }

    [Fact]
    public void KeywordNamedColumnsAndValuesAreEscapedInCodeAndLeftAsTheyAreInTheNamesVerifyModelCompares()
    {
        string source = $$"""
            {{Usings}}
            public sealed class Lot
            {
                public int @long { get; set; }
                public int? @fixed { get; set; }
                public string @class { get; set; } = "";
                public string @event { get; set; } = "";
                [ConcurrencyCheck] public int @lock { get; set; }
            }

            public sealed record LotContract(int @long, string @class)
            {
                public string @event { get; init; } = "";
            }

            public sealed record LotValues(string @class, string @event);
            public sealed record LotPatch(Optional<string> @class, Optional<string> @event);

            public sealed record LotFilter
            {
                public Optional<string> @class { get; init; }
            }

            [GeneratedRepository(typeof(Lot), Key = nameof(Lot.@long))]
            [AlternateKey(nameof(Lot.@fixed))]
            internal sealed partial class LotRepository(DbContext context) :
                IGetById<LotContract, int>,
                IGetPage<LotContract>,
                IAdd<LotContract, LotValues>,
                IUpdateById<LotContract, int, LotValues, int>,
                IUpdateById<LotContract, int, LotPatch, int>,
                IUpsertByAlternateKey<LotContract, int, LotValues>,
                ICountFiltered<LotContract, LotFilter>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("new global::LotContract(entity.@long, entity.@class) { @event = entity.@event }", generated, StringComparison.Ordinal);
        Assert.Contains("new() { @class = values.@class, @event = values.@event, @fixed = key }", generated, StringComparison.Ordinal);
        Assert.Contains("entry.Property(entity => entity.@lock).OriginalValue = expectedVersion;", generated, StringComparison.Ordinal);
        Assert.Contains("if (filter.@class.HasValue)", generated, StringComparison.Ordinal);
        Assert.Contains("key.Properties[0].Name != \"long\"", generated, StringComparison.Ordinal);
        Assert.Contains("entity.FindProperty(\"fixed\")", generated, StringComparison.Ordinal);
        Assert.Contains("property.Name != \"class\" && property.Name != \"event\"", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyModelChecksEachColumnAnUpdateOrUpsertWritesToAStoredRowAndNotTheAlternateKey()
    {
        const string ColumnLoop = "foreach (string column in new string[] { ";
        string source = Usings + """
            public sealed class Gauge
            {
                public int Id { get; set; }
                public int? Tag { get; set; }
                public string? Label { get; set; }
                public int? Reading { get; set; }
                [ConcurrencyCheck] public int Revision { get; set; }
            }

            public sealed record GaugeContract(int Id, string? Label);
            public sealed record GaugeValues(string? Label, int? Reading);
            public sealed record GaugeSync(int? Tag, string? Label);
            public sealed record GaugeTag(int? Tag);

            [GeneratedRepository(typeof(Gauge))]
            [AlternateKey(nameof(Gauge.Tag))]
            internal sealed partial class GaugeRepository(DbContext context) :
                IUpdateById<GaugeContract, int, GaugeValues, int>,
                IUpsertByAlternateKey<GaugeContract, int, GaugeSync>,
                IUpsertByAlternateKey<GaugeContract, int, GaugeTag>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains(ColumnLoop + "\"Label\", \"Reading\" })", generated, StringComparison.Ordinal);
        Assert.Contains("problems.Add(\"An update of 'GaugeValues' writes column '\" + column + \"', which the model does not save after the insert.\");", generated, StringComparison.Ordinal);
        Assert.Contains("if (entity.FindProperty(column) is { } written && written.GetAfterSaveBehavior() != global::Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Save)", generated, StringComparison.Ordinal);
        Assert.Contains(ColumnLoop + "\"Label\" })", generated, StringComparison.Ordinal);
        Assert.Contains("problems.Add(\"An upsert of 'GaugeSync' writes column '\" + column + \"', which the model does not save after the insert.\");", generated, StringComparison.Ordinal);
        Assert.DoesNotContain(ColumnLoop + " })", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("'GaugeTag' writes column", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void VerifyModelNamesAGenericOrNestedValuesTypeWithoutItsNamespaces()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}

            namespace Stock
            {
                public sealed record Tagged<T>(string Name, int Count);

                public static class Drafts
                {
                    public sealed record Renamed(string Name);
                }

                [AlternateKey(nameof(Item.ExternalId))]
                {{Head}} :
                    IAdd<ItemContract, Tagged<string>>,
                    IUpsertByAlternateKey<ItemContract, int, Tagged<Drafts.Renamed?>>,
                    IUpdateById<ItemContract, int, Drafts.Renamed, DateTimeOffset?>;
            }
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("An insert of 'Tagged<string>' leaves", generated, StringComparison.Ordinal);
        Assert.Contains("An upsert of 'Tagged<Drafts.Renamed?>' writes", generated, StringComparison.Ordinal);
        Assert.Contains("An update of 'Drafts.Renamed' writes", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void DiagnosticNamesAGenericNestedValuesTypeWithItsContainingTypeAndTypeArguments()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}

            namespace Stock
            {
                public static class Drafts
                {
                    public sealed record Labelled<T>(string Name, int Count, T Label);
                }

                {{Head}} : IAdd<ItemContract, Drafts.Labelled<string?>>;
            }
            """;

        Diagnostic diagnostic = Assert.Single(Run(source).Diagnostics);

        Assert.Equal("DWL004", diagnostic.Id);
        Assert.Contains("'Drafts.Labelled<string?>.Label' is written", diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void KeywordNamedRepositoryClassContextParameterSortMemberAndMappedPathAreEscaped()
    {
        string source = $$"""
            {{Usings}}
            public sealed class Maker
            {
                public int Id { get; set; }
                public string @class { get; set; } = "";
            }

            public sealed class Part
            {
                public int Id { get; set; }
                public int? MakerId { get; set; }
                public Maker? @object { get; set; }
            }

            public sealed record PartContract(int Id, string? @default);
            public enum PartColumn { Id, @default }

            public sealed record PartFilter(int Page, int PageSize) : IPagedRequest
            {
                public Optional<string?> @default { get; init; }
                public Optional<SortOrder<PartColumn>> @switch { get; init; }
            }

            [MapColumn(nameof(PartContract.@default), "object.class")]
            [GeneratedRepository(typeof(Part))]
            internal sealed partial class @class(DbContext @base) : IGetById<PartContract, int>, IGetFilteredPage<PartContract, PartFilter>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("partial class @class", generated, StringComparison.Ordinal);
        Assert.Contains("rows = @base.Set<global::Part>();", generated, StringComparison.Ordinal);
        Assert.Contains("new global::PartContract(entity.Id, entity.@object!.@class)", generated, StringComparison.Ordinal);
        Assert.Contains("entity => entity.@object!.@class == value);", generated, StringComparison.Ordinal);
        Assert.Contains("if (!filter.@switch.HasValue)", generated, StringComparison.Ordinal);
        Assert.Contains("case global::PartColumn.@default:", generated, StringComparison.Ordinal);
        Assert.Contains("OrderByDescending(query, entity => entity.@object!.@class)", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void ContextualKeywordNamesAreEscapedWhereTheGeneratedCodeWouldReadThemAsKeywords()
    {
        string source = $$"""
            {{Usings}}
            public sealed class Job
            {
                public int Id { get; set; }
                public string @await { get; set; } = "";
            }

            public sealed record JobContract(int Id, string @await);
            public sealed record JobValues(string @await);

            [GeneratedRepository(typeof(Job))]
            internal sealed partial class @record(DbContext @await) : IAdd<JobContract, JobValues>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("partial class @record", generated, StringComparison.Ordinal);
        Assert.Contains("new() { @await = values.@await }", generated, StringComparison.Ordinal);
        Assert.Contains("await @await.SaveChangesAsync(cancellationToken);", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void HandWrittenPagedMethodGetsTheGeneratedHelpersWithoutAPagedAction()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}
            public sealed record ItemQuery(int Page, int PageSize, string? Search = null) : IPagedRequest;

            [GeneratedRepository(typeof(Item))]
            internal sealed partial class ItemRepository(DbContext context) : IGetById<ItemContract, int>
            {
                public Task<PagedResult<ItemContract>> ListAsync(ItemQuery request, CancellationToken cancellationToken)
                {
                    IQueryable<Item> query = context.Set<Item>();
                    if (request.Search is { } search)
                    {
                        query = query.Where(item => item.Name.Contains(search));
                    }

                    return ToPageAsync(query.OrderBy(item => item.Id).Select(Projection), request.Page, request.PageSize, cancellationToken);
                }
            }
            """;

        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning));
    }

    [Fact]
    public void ActionsInheritedThroughOneInterfaceGenerateTheSameCodeAsActionsListedOnTheClass()
    {
        const string Actions = "IGetById<ItemContract, int>, IGetPage<ItemContract>, IAdd<ItemContract, ItemValues>, IDeleteByAlternateKey<ItemContract, int>";
        const string Keyed = "[AlternateKey(nameof(Item.ExternalId))] " + Head;
        const string Registration = "        global::Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddScoped<global::IItemRepository, ItemRepository>(services);";

        string listed = Generated($"{Usings}{Contract}\n{Keyed} : {Actions};");
        string inherited = Generated($"{Usings}{Contract}\npublic interface IItemRepository : {Actions};\n{Keyed} : IItemRepository;");

        Assert.Contains(Registration, inherited, StringComparison.Ordinal);
        Assert.Equal(listed, inherited.Replace(Registration + Environment.NewLine, string.Empty, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("public sealed class Order { public int OrderId { get; set; } }", "entity.OrderId.Equals(id)")]
    [InlineData("public sealed class Order { public int ID { get; set; } }", "entity.ID.Equals(id)")]
    [InlineData("public sealed class Order { public int OrderId { get; set; } public int Id { get; set; } }", "entity.Id.Equals(id)")]
    [InlineData("public sealed class Order { public int Id { get; set; } [Key] public int Number { get; set; } }", "entity.Number.Equals(id)")]
    [InlineData("[PrimaryKey(nameof(Order.Number))] public sealed class Order { [Key] public int Id { get; set; } public int Number { get; set; } }", "entity.Number.Equals(id)")]
    public void KeyIsFoundByAttributeBeforeConvention(string entity, string expected)
    {
        string generated = Generated(
            $"{Usings}{entity}\n{Contract}\n[GeneratedRepository(typeof(Order))] internal sealed partial class OrderRepository(DbContext context) : IDeleteById<ItemContract, int>;");

        Assert.Contains(expected, generated, StringComparison.Ordinal);
    }

    [Fact]
    public void KeyNamedOnTheRepositoryWinsOverTheOneTheEntitySuggests()
    {
        string generated = Generated(
            $"{Usings}public sealed class Order {{ public int Id {{ get; set; }} public int Number {{ get; set; }} }}\n{Contract}\n"
            + "[GeneratedRepository(typeof(Order), Key = nameof(Order.Number))] internal sealed partial class OrderRepository(DbContext context) : IDeleteById<ItemContract, int>;");

        Assert.Contains("entity.Number.Equals(id)", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void WrittenValueFollowsAMappedNameToItsColumnOnInsertAndOnUpdate()
    {
        string generated = Generated(
            $"{Usings}{Contract}\npublic sealed record ItemTitle(string Title, int Count);\n"
            + "[AlternateKey(nameof(Item.ExternalId))] [MapColumn(nameof(ItemTitle.Title), nameof(Item.Name))] "
            + Head + " : IUpsertByAlternateKey<ItemContract, int, ItemTitle>;");

        Assert.Contains("new() { Name = values.Title, Count = values.Count, ExternalId = key }", generated, StringComparison.Ordinal);
        Assert.Contains("existing.Name = values.Title;", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void NullableValueWrittenToAColumnThatCannotBeNullIsWarnedOnAndForgivenInTheGeneratedWrites()
    {
        string source = $"{Usings}{Contract}\npublic sealed record ItemDraft(string? Name, int Count);\npublic sealed record ItemPatch(Optional<string?> Name);\n"
            + "[AlternateKey(nameof(Item.ExternalId))] " + Head
            + " : IAdd<ItemContract, ItemDraft>, IUpsertByAlternateKey<ItemContract, int, ItemDraft>, IUpdateById<ItemContract, int, ItemDraft, DateTimeOffset?>, IUpdateById<ItemContract, int, ItemPatch, DateTimeOffset?>;";

        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Equal(["DWL017", "DWL017"], diagnostics.Select(diagnostic => diagnostic.Id));
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning));
        string generated = updated.SyntaxTrees.Last().ToString();
        Assert.Contains("new() { Name = values.Name!, Count = values.Count }", generated, StringComparison.Ordinal);
        Assert.Contains("new() { Name = values.Name!, Count = values.Count, ExternalId = key }", generated, StringComparison.Ordinal);
        Assert.Contains("existing.Name = values.Name!;", generated, StringComparison.Ordinal);
        Assert.Contains("existing.Name = values.Name.Value!;", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void InterfaceValuesTypeWritesThePropertiesItsBaseInterfacesDeclare()
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Contract}\npublic interface INamed {{ string Name {{ get; }} }}\npublic interface IDraft : INamed {{ int Count {{ get; }} }}\n"
            + Head + " : IAdd<ItemContract, IDraft>, IUpdateById<ItemContract, int, IDraft, DateTimeOffset?>;");

        Assert.Contains("new() { Count = values.Count, Name = values.Name }", generated, StringComparison.Ordinal);
        Assert.Contains("existing.Name = values.Name;", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void UpsertTakesTheAlternateKeyOnlyFromItsKeyArgumentWhenTheValuesTypeAlsoWritesIt()
    {
        const string KeyFromArgument = "ExternalId = key";
        string generated = GeneratedAndCompiled(
            $"{Usings}{Contract}\npublic sealed record ItemKeyed(int? ExternalId, string Name, int Count);\n"
            + "[AlternateKey(nameof(Item.ExternalId))] " + Head + " : IAdd<ItemContract, ItemKeyed>, IUpsertByAlternateKey<ItemContract, int, ItemKeyed>;");

        Assert.Contains("new() { ExternalId = values.ExternalId, Name = values.Name, Count = values.Count }", generated, StringComparison.Ordinal);
        Assert.Contains("new() { Name = values.Name, Count = values.Count, " + KeyFromArgument + " }", generated, StringComparison.Ordinal);
        Assert.Equal(generated.IndexOf(KeyFromArgument, StringComparison.Ordinal), generated.LastIndexOf(KeyFromArgument, StringComparison.Ordinal));
        Assert.DoesNotContain("existing.ExternalId =", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PlainStruct, "Code", "entity.Mark.Equals(key)", "entry.Entity.Mark.Equals(key)")]
    [InlineData(PlainStruct, "Code?", "entity.Mark.Equals(key)", "entry.Entity.Mark.Equals(key)")]
    [InlineData("public readonly record struct Code(int V);", "Code?", "entity.Mark == key", "entry.Entity.Mark == key")]
    [InlineData(StructComparedWithInt, "Code", "entity.Mark.Equals(key)", "entry.Entity.Mark.Equals(key)")]
    [InlineData(StructComparedWithInt, "Code?", "entity.Mark.Equals(key)", "entry.Entity.Mark.Equals(key)")]
    public void AlternateKeyIsFoundWithEqualsOnlyWhenItsTypeDeclaresNoEqualityOperator(string code, string column, string stored, string staged)
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Stamped(code, column)}public sealed record StampValues(string Label);\n"
            + "[AlternateKey(nameof(Stamp.Mark))] " + StampHead + " : IUpsertByAlternateKey<StampContract, Code, StampValues>, IDeleteByAlternateKey<StampContract, Code>;");

        Assert.Contains($"entity => {stored}, cancellationToken)", generated, StringComparison.Ordinal);
        Assert.Contains($"Added && {staged})?.Entity", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void UpdateChecksTheVersionTheCallerReadAndWritesItsValuesEvenWhenTheyAreUnchanged()
    {
        string generated = Generated($"{Usings}{Contract}\n{Head} : IUpdateById<ItemContract, int, ItemValues, DateTimeOffset?>;");

        Assert.Contains("entry.Property(entity => entity.ChangedAt).OriginalValue = expectedVersion;", generated, StringComparison.Ordinal);
        Assert.Contains("entry.Property(entity => entity.Name).IsModified = true;", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void UpdatesWithDifferentValuesTypesCompileSideBySide()
    {
        string source = $"{Usings}{Contract}\npublic sealed record Rename(string Name);\npublic sealed record Recount(int Count);\n"
            + $"{Head} : IUpdateById<ItemContract, int, Rename, DateTimeOffset?>, IUpdateById<ItemContract, int, Recount, DateTimeOffset?>;";

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("existing.Name = values.Name;", generated, StringComparison.Ordinal);
        Assert.Contains("existing.Count = values.Count;", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        "public sealed record Patch(Optional<string> Heading, Optional<int?> Points);",
        "[MapColumn(nameof(Patch.Heading), nameof(Ticket.Title))] ",
        "if (!(values.Heading.HasValue || values.Points.HasValue))",
        "existing.Title = values.Heading.Value;")]
    [InlineData(
        "public sealed record Patch(int Priority, Optional<string?> Note);",
        "",
        "existing.Priority = values.Priority;",
        "if (values.Note.HasValue)")]
    [InlineData(
        "public sealed record Patch;",
        "",
        "GetValueComparer().Equals(existing.Revision, expectedVersion)",
        "throw new global::Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException(")]
    public void PatchValuesTypeWritesEachOptionalValueOnlyWhenItIsSet(string values, string mapping, string expected, string alsoExpected)
    {
        string generated = GeneratedAndCompiled($"{Usings}{Tickets}{values}\n{mapping}{TicketHead} : IUpdateById<TicketContract, int, Patch, int>;");

        Assert.Contains(expected, generated, StringComparison.Ordinal);
        Assert.Contains(alsoExpected, generated, StringComparison.Ordinal);
    }

    [Fact]
    public void RegistrationIsLeftOutOfAProjectWithoutAServiceCollection()
    {
        GeneratorDriverRunResult result = CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGenerators(Compile($"{Usings}{Contract}\n{Repository}", withDependencyInjection: false), TestContext.Current.CancellationToken)
            .GetRunResult();

        string generated = Assert.Single(result.GeneratedTrees).GetText(TestContext.Current.CancellationToken).ToString();
        Assert.DoesNotContain("IServiceCollection", generated, StringComparison.Ordinal);
        Assert.Contains("IServiceCollection", Generated($"{Usings}{Contract}\n{Repository}"), StringComparison.Ordinal);
    }

    [Fact]
    public void EditThatLeavesTheRepositoryAloneReusesTheGeneratedCode()
    {
        CSharpCompilation compilation = Compile($"{Usings}{Contract}\n{Repository}");
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new RepositoryGenerator().AsSourceGenerator()],
            parseOptions: s_parseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGenerators(compilation, TestContext.Current.CancellationToken);
        CSharpCompilation edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("public sealed class Unrelated;", s_parseOptions, cancellationToken: TestContext.Current.CancellationToken));
        driver = driver.RunGenerators(edited, TestContext.Current.CancellationToken);

        IncrementalGeneratorRunStep step = Assert.Single(driver.GetRunResult().Results[0].TrackedSteps[RepositoryGenerator.RepositoryModelStep]);
        Assert.All(step.Outputs, output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    [Fact]
    public void ContractMemberWithoutAColumnInAReferencedAssemblyIsReportedOnTheRepositoryClass()
    {
        const string Catalog = """
            namespace Catalog;

            public sealed class Product
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
            }

            public sealed record ProductContract(int Id, string Title);
            """;
        using MemoryStream image = new();
        Assert.True(Compile(Catalog).WithAssemblyName("Catalog").Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success);
        string source = $"{Usings}[GeneratedRepository(typeof(Catalog.Product))] internal sealed partial class ProductRepository(DbContext context) : IGetById<Catalog.ProductContract, int>;";

        GeneratorDriverRunResult result = CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGenerators(Compile(source).AddReferences(MetadataReference.CreateFromImage(image.ToArray())), TestContext.Current.CancellationToken)
            .GetRunResult();

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("DWL002", diagnostic.Id);
        Assert.Equal("ProductRepository", source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Fact]
    public void RegistrationNamesTheRepositoryInterfaceAndItsActionsButNotSystemOrMarkerInterfaces()
    {
        const string Prefix = "ServiceCollectionServiceExtensions.AddScoped<";
        const string Suffix = ", ItemRepository>(services);";
        string generated = GeneratedAndCompiled(
            $"{Usings}{Contract}\npublic interface IItemRepository : IGetById<ItemContract, int>;\npublic interface IAuditable;\n"
            + Head + " : IItemRepository, IAuditable, IDisposable { public void Dispose() { } }");

        string[] registered = [.. generated
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.EndsWith(Suffix, StringComparison.Ordinal))
            .Select(line => line[(line.IndexOf(Prefix, StringComparison.Ordinal) + Prefix.Length)..^Suffix.Length])];
        string[] expected = ["global::IItemRepository", "global::Dowel.IGetById<global::ItemContract, int>"];
        Assert.Equal(expected, registered);
    }

    [Fact]
    public void RepositoriesWithTheSameClassNameInDifferentNamespacesEachGenerateTheirOwnFile()
    {
        string source = $"{Usings}{Contract}\n{Repository}\n"
            + $"namespace Sales {{ {Repository} }}\n"
            + $"namespace Billing {{ {Repository} }}";

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        string[] expected = ["Billing.ItemRepository.g.cs", "ItemRepository.g.cs", "Sales.ItemRepository.g.cs"];
        Assert.Equal(expected, driver.GetRunResult().Results[0].GeneratedSources.Select(generated => generated.HintName).Order(StringComparer.Ordinal));
    }

    private static string Guarded(string setter)
    {
        return $"public class Guarded {{ public int Id {{ get; set; }} public int? ExternalId {{ get; set; }} public string? Note {{ get; {setter}; }} [ConcurrencyCheck] public int Revision {{ get; set; }} }}\n"
            + "public sealed record GuardedContract(int Id, string? Note);\npublic sealed record GuardedValues(string? Note);";
    }

    private static string Stamped(string code, string column)
    {
        return $"{code}\npublic sealed class Stamp {{ public int Id {{ get; set; }} public {column} Mark {{ get; set; }} public string Label {{ get; set; }} = \"\"; }}\n"
            + "public sealed record StampContract(int Id, string Label);\n";
    }

    private static string Generated(string source)
    {
        GeneratorDriverRunResult result = Run(source);

        Assert.Empty(result.Diagnostics);
        return Assert.Single(result.GeneratedTrees).GetText(TestContext.Current.CancellationToken).ToString();
    }

    private static string GeneratedAndCompiled(string source)
    {
        CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGeneratorsAndUpdateCompilation(Compile(source), out Compilation updated, out ImmutableArray<Diagnostic> diagnostics, TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);
        Assert.Empty(updated.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning));
        return updated.SyntaxTrees.Last().ToString();
    }

    private static GeneratorDriverRunResult Run(string source)
    {
        return CSharpGeneratorDriver.Create(new RepositoryGenerator())
            .WithUpdatedParseOptions(s_parseOptions)
            .RunGenerators(Compile(source), TestContext.Current.CancellationToken)
            .GetRunResult();
    }

    private static CSharpCompilation Compile(string source, bool withDependencyInjection = true)
    {
        string trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        IEnumerable<MetadataReference> references = trusted
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(path => withDependencyInjection || !Path.GetFileName(path).StartsWith("Microsoft.Extensions.DependencyInjection", StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path));

        return CSharpCompilation.Create(
            "Generated",
            [CSharpSyntaxTree.ParseText(source, s_parseOptions)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions(s_sdkDefaultNoWarn));
    }
}
