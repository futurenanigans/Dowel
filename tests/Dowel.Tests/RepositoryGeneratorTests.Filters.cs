using Microsoft.CodeAnalysis;
using Xunit;

namespace Dowel.Tests;

// Runs the generator over filter types: where each filter diagnostic is reported, and that the helpers one filter
// type gets are shared by the actions that take it and by a hand-written method.
public partial class RepositoryGeneratorTests
{
    private const string Paged = "public sealed record ItemFilter(int Page, int PageSize) : IPagedRequest";
    private const string Filtered = Head + " : IGetFilteredPage<ItemContract, ItemFilter>, ICountFiltered<ItemContract, ItemFilter>;";
    private const string ThroughPagedRequest = "((global::Dowel.IPagedRequest)filter)";

    [Theory]
    [InlineData("DWL005", "Title", Paged + " { public Optional<string> Title { get; init; } }", Filtered)]
    [InlineData("DWL006", "Name", Paged + " { public Optional<int> Name { get; init; } }", Filtered)]
    [InlineData("DWL006", "Name", Paged + " { public Optional<string?> Name { get; init; } }", Filtered)]
    [InlineData("DWL006", "Count", Paged + " { public Optional<List<string>> Count { get; init; } }", Filtered)]
    [InlineData("DWL006", "Count", Paged + " { public Optional<ValueRange<long>> Count { get; init; } }", Filtered)]
    [InlineData("DWL006", "Count", Paged + " { public Optional<int?> Count { get; init; } }", Filtered)]
    [InlineData("DWL007", "Search", Paged + " { public Optional<string> Name { get; init; } public string? Search { get; init; } }", Filtered)]
    [InlineData(
        "DWL007",
        "Search",
        "public interface ISearched { string? Search { get; } } public interface IItemFilter : ISearched, IPagedRequest { Optional<string> Name { get; } }",
        Head + " : IGetFilteredPage<ItemContract, IItemFilter>;")]
    [InlineData("DWL012", "Title", "public enum ItemColumn { Name, Title } " + Paged + " { public Optional<SortOrder<ItemColumn>> Sort { get; init; } }", Filtered)]
    [InlineData("DWL012", "ThenSort", "public enum ItemColumn { Name } " + Paged + " { public Optional<SortOrder<ItemColumn>> Sort { get; init; } public Optional<SortOrder<ItemColumn>> ThenSort { get; init; } }", Filtered)]
    [InlineData(
        "DWL012",
        "Items",
        "public sealed class Basket { public int Id { get; set; } public List<Item> Items { get; set; } = []; } public sealed record BasketContract(int Id); public enum BasketColumn { Id, Items } public sealed record BasketFilter { public Optional<SortOrder<BasketColumn>> Sort { get; init; } }",
        "[GeneratedRepository(typeof(Basket))] internal sealed partial class BasketRepository(DbContext context) : ICountFiltered<BasketContract, BasketFilter>;")]
    [InlineData("DWL013", "ItemFilter", Paged + ";", Filtered)]
    [InlineData("DWL014", "ExternalId", Paged + " { public Optional<ValueRange<Guid>> ExternalId { get; init; } }", Filtered)]
    [InlineData(
        "DWL001",
        "ItemRepository",
        Paged + " { public Optional<string> Name { get; init; } } public sealed record NameContract(string Name);",
        "[GeneratedRepository(typeof(Keyless))] internal sealed partial class ItemRepository(DbContext context) : IGetFilteredPage<NameContract, ItemFilter>;")]
    [InlineData(
        "DWL016",
        "IItemFilter",
        "public interface INamed { Optional<string> Name { get; } } public interface ILabelled { Optional<string> Name { get; } } public interface IItemFilter : INamed, ILabelled;",
        Head + " : ICountFiltered<ItemContract, IItemFilter>;")]
    [InlineData(
        "DWL016",
        "IItemFilter",
        "public interface IPaged { int Page { get; } } public interface IItemFilter : IPaged, IPagedRequest { Optional<string> Name { get; } }",
        Head + " : IGetFilteredPage<ItemContract, IItemFilter>;")]
    public void FilterMismatchIsReportedOnTheDeclarationThatCausedIt(string expected, string reportedOn, string filter, string repository)
    {
        string source = $"{Usings}{Contract}\n{filter}\n{repository}";
        GeneratorDriverRunResult result = Run(source);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(expected, diagnostic.Id);
        Assert.Equal(reportedOn, source.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length));
    }

    [Theory]
    [InlineData(
        "public sealed record OrderContract(int Id, int Account);",
        "[MapColumn(nameof(OrderContract.Account), nameof(Order.CustomerId))] ",
        "Optional<int> Account",
        "entity.CustomerId == value")]
    [InlineData(
        "public sealed record OrderContract(int Id) { public int Account { get; init; } }",
        "[MapColumn(nameof(OrderContract.Account), nameof(Order.CustomerId))] ",
        "Optional<int> Account",
        "entity.CustomerId == value")]
    [InlineData(
        "public sealed record OrderContract(int Id, string Buyer);",
        "[MapColumn(nameof(OrderContract.Buyer), \"Customer.Name\")] ",
        "Optional<string> Buyer",
        "entity.Customer.Name == value")]
    [InlineData(
        "public sealed record OrderContract(int Id);",
        "",
        "Optional<int?> ReferrerId",
        "entity.ReferrerId == value")]
    [InlineData(
        "public sealed class OrderContract { private OrderContract() { } }",
        "",
        "Optional<int> CustomerId",
        "entity.CustomerId == value")]
    public void FilterConditionComparesTheColumnItsNameResolvesTo(string contract, string mapping, string condition, string expected)
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Shop}{contract}\npublic sealed record OrderFilter {{ public {condition} {{ get; init; }} }}\n"
            + $"{mapping}{OrderHead} : ICountFiltered<OrderContract, OrderFilter>;");

        Assert.Contains($"entity => {expected});", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PlainStruct, "Code", "Optional<Code>", "entity.Mark.Equals(value)")]
    [InlineData(PlainStruct, "Code?", "Optional<Code>", "entity.Mark.Equals(value)")]
    [InlineData(PlainStruct, "Code?", "Optional<Code?>", "entity.Mark.Equals(value)")]
    [InlineData("public readonly record struct Code(int V);", "Code?", "Optional<Code?>", "entity.Mark == value")]
    [InlineData(StructComparedWithInt, "Code", "Optional<Code>", "entity.Mark.Equals(value)")]
    [InlineData(StructComparedWithInt, "Code?", "Optional<Code?>", "entity.Mark.Equals(value)")]
    public void EqualityConditionCallsEqualsOnlyWhenTheColumnTypeDeclaresNoEqualityOperator(string code, string column, string condition, string expected)
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Stamped(code, column)}public sealed record StampFilter {{ public {condition} Mark {{ get; init; }} }}\n"
            + StampHead + " : ICountFiltered<StampContract, StampFilter>;");

        Assert.Contains($"entity => {expected});", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void ColumnReadThroughANullableNavigationCompilesWithoutAWarningInTheProjectionFilterAndSort()
    {
        string source = $$"""
            {{Usings}}
            public sealed class Owner
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
            }

            public sealed class Pet
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public int? OwnerId { get; set; }
                public Owner? Owner { get; set; }
            }

            public sealed record PetContract(int Id, string Name, string? OwnerName);
            public enum PetColumn { Name, OwnerName }

            public sealed record PetFilter(int Page, int PageSize) : IPagedRequest
            {
                public Optional<string?> OwnerName { get; init; }
                public Optional<SortOrder<PetColumn>> Sort { get; init; }
            }

            [MapColumn(nameof(PetContract.OwnerName), "Owner.Name")]
            [GeneratedRepository(typeof(Pet))]
            internal sealed partial class PetRepository(DbContext context) : IGetById<PetContract, int>, IGetFilteredPage<PetContract, PetFilter>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("new global::PetContract(entity.Id, entity.Name, entity.Owner!.Name)", generated, StringComparison.Ordinal);
        Assert.Contains("entity => entity.Owner!.Name == value);", generated, StringComparison.Ordinal);
        Assert.Contains("OrderByDescending(query, entity => entity.Owner!.Name)", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("byte", "Level")]
    [InlineData("sbyte", "Offset")]
    [InlineData("DateTimeOffset", "TakenAt")]
    [InlineData("DateOnly", "Day")]
    public void RangeOverAnOrderedColumnTypeComparesBothBounds(string bound, string column)
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}public sealed class Reading {{ public int Id {{ get; set; }} public byte Level {{ get; set; }} public sbyte Offset {{ get; set; }} public DateTimeOffset TakenAt {{ get; set; }} public DateOnly Day {{ get; set; }} }}\n"
            + "public sealed record ReadingContract(int Id);\n"
            + $"public sealed record ReadingFilter {{ public Optional<ValueRange<{bound}>> {column} {{ get; init; }} }}\n"
            + "[GeneratedRepository(typeof(Reading))] internal sealed partial class ReadingRepository(DbContext context) : ICountFiltered<ReadingContract, ReadingFilter>;");

        Assert.Contains($"entity => entity.{column} >= min", generated, StringComparison.Ordinal);
        Assert.Contains($"entity => entity.{column} <= max", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void FilteredPageAndCountOfOneFilterTypeShareOneApplyFilter()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}
            public enum ItemColumn { Name, Count }

            public sealed record ItemFilter(int Page, int PageSize) : IPagedRequest
            {
                public Optional<string> Name { get; init; }
                public Optional<string?> Note { get; init; }
                public Optional<IReadOnlyList<int>> Id { get; init; }
                public Optional<ValueRange<int>> Count { get; init; }
                public Optional<SortOrder<ItemColumn>> Sort { get; init; }
            }

            {{Filtered}}
            """;

        string generated = GeneratedAndCompiled(source);

        string[] declarations = generated.Split("private static global::System.Linq.IQueryable<global::Item> ApplyFilter(");
        Assert.Equal(2, declarations.Length);
        Assert.Contains("ApplySort(ApplyFilter(", generated, StringComparison.Ordinal);
        Assert.Contains("CountAsync(ApplyFilter(", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void InterfaceFilterAppliesTheConditionAndTheSortItsBaseInterfacesDeclare()
    {
        const string NameCondition = "if (filter.Name.HasValue)";
        string source = $$"""
            {{Usings}}
            {{Contract}}
            public enum ItemColumn { Name, Count }

            public interface INamed
            {
                Optional<string> Name { get; }
            }

            public interface ICounted : INamed
            {
                Optional<ValueRange<int>> Count { get; }
            }

            public interface ISorted : INamed
            {
                Optional<SortOrder<ItemColumn>> Sort { get; }
            }

            public interface IItemFilter : ICounted, ISorted, IPagedRequest
            {
            }

            {{Head}} : IGetFilteredPage<ItemContract, IItemFilter>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Equal(2, generated.Split(NameCondition).Length);
        Assert.Contains("entity => entity.Name == value);", generated, StringComparison.Ordinal);
        Assert.Contains("entity => entity.Count >= min", generated, StringComparison.Ordinal);
        Assert.Contains("if (!filter.Sort.HasValue)", generated, StringComparison.Ordinal);
        Assert.Contains("OrderByDescending(query, entity => entity.Count)", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void InterfaceFilterThatRedeclaresAPropertyTwoBaseInterfacesDeclareReadsItsOwn()
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Contract}\npublic interface INamed {{ Optional<string> Name {{ get; }} }} public interface ILabelled {{ Optional<string> Name {{ get; }} }}\n"
            + "public interface IItemFilter : INamed, ILabelled { new Optional<string> Name { get; } }\n"
            + Head + " : ICountFiltered<ItemContract, IItemFilter>;");

        Assert.Contains("entity => entity.Name == value);", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void HandWrittenFilteredPageStillGetsTheHelpersTheGeneratedCountUses()
    {
        string source = $$"""
            {{Usings}}
            {{Contract}}
            public sealed record ItemFilter(int Page, int PageSize) : IPagedRequest
            {
                public Optional<string> Name { get; init; }
            }

            [GeneratedRepository(typeof(Item))]
            internal sealed partial class ItemRepository(DbContext context) : IGetFilteredPage<ItemContract, ItemFilter>, ICountFiltered<ItemContract, ItemFilter>
            {
                public Task<PagedResult<ItemContract>> ListAsync(ItemFilter filter, CancellationToken cancellationToken)
                {
                    IQueryable<Item> query = ApplyFilter(context.Set<Item>(), filter);
                    return ToPageAsync(ApplySort(query, filter).Select(Projection), filter.Page, filter.PageSize, cancellationToken);
                }
            }
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.DoesNotContain(".ListAsync(", generated, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sealed class ItemFilter : IPagedRequest { int IPagedRequest.Page => 1; int IPagedRequest.PageSize => 10;", ThroughPagedRequest + ".Page,", ThroughPagedRequest + ".PageSize,")]
    [InlineData("sealed class ItemFilter : IPagedRequest { public int Page => 1; int IPagedRequest.PageSize => 10;", "filter.Page,", ThroughPagedRequest + ".PageSize,")]
    [InlineData("sealed class ItemFilter : IPagedRequest { int IPagedRequest.Page => 1; public int PageSize => 10;", ThroughPagedRequest + ".Page,", "filter.PageSize,")]
    [InlineData("readonly struct ItemFilter : IPagedRequest { int IPagedRequest.Page => 1; int IPagedRequest.PageSize => 10;", ThroughPagedRequest + ".Page,", ThroughPagedRequest + ".PageSize,")]
    public void PageMemberTheFilterImplementsExplicitlyIsReadThroughTheInterface(string declaration, string page, string pageSize)
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}{Contract}\npublic {declaration} public Optional<string> Name {{ get; init; }} }}\n"
            + Head + " : IGetFilteredPage<ItemContract, ItemFilter>;");

        Assert.Contains(page, generated, StringComparison.Ordinal);
        Assert.Contains(pageSize, generated, StringComparison.Ordinal);
    }

    [Fact]
    public void CountNeedsNeitherAKeyNorAPagedFilter()
    {
        string generated = GeneratedAndCompiled(
            $"{Usings}public sealed record NameContract(string Name);\npublic sealed record NameFilter {{ public Optional<string> Name {{ get; init; }} }}\n"
            + "[GeneratedRepository(typeof(Keyless))] internal sealed partial class NameRepository(DbContext context) : ICountFiltered<NameContract, NameFilter>;");

        Assert.Contains("ApplyFilter(", generated, StringComparison.Ordinal);
        Assert.DoesNotContain("ApplySort(", generated, StringComparison.Ordinal);
    }
}
