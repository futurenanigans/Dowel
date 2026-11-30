using Xunit;

namespace Dowel.Tests;

// The ways a repository adjusts what is generated for it: filter helpers for a hand-written method, a hook on every
// generated query, and a concurrency token named on the repository.
public partial class RepositoryGeneratorTests
{
    private const string ItemFilter = """
        public sealed record ItemFilter(int Page, int PageSize) : IPagedRequest
        {
            public Optional<string> Name { get; init; }
        }

        """;

    [Fact]
    public void FilterAskedForOnTheRepositoryGetsItsHelpersWithoutAGeneratedAction()
    {
        string repository = "[GenerateFilter(typeof(ItemFilter))] " + Head + """
             : IGetById<ItemContract, int>
            {
                public Task<PagedResult<ItemContract>> SearchAsync(ItemFilter filter, CancellationToken cancellationToken)
                {
                    IQueryable<Item> rows = ApplyFilter(Rows(), filter).Where(item => item.Count > 0);
                    return ToPageAsync(ApplySort(rows, filter).Select(Projection), filter.Page, filter.PageSize, cancellationToken);
                }
            }
            """;

        string generated = GeneratedAndCompiled($"{Usings}{Contract}\n{ItemFilter}{repository}");

        Assert.Contains("ApplyFilter(global::System.Linq.IQueryable<global::Item> query, global::ItemFilter filter)", generated, StringComparison.Ordinal);
        Assert.Contains("ApplySort(global::System.Linq.IQueryable<global::Item> query, global::ItemFilter filter)", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void PartialShapeQueryIsTheHookEveryGeneratedQueryStartsFrom()
    {
        string repository = Head + """
             : IGetById<ItemContract, int>, IDeleteById<ItemContract, int>
            {
                partial void ShapeQuery(ref IQueryable<Item> query)
                {
                    query = query.Where(item => item.Count > 0);
                }
            }
            """;

        string generated = GeneratedAndCompiled($"{Usings}{Contract}\n{repository}");

        Assert.Contains("ShapeQuery(ref rows);", generated, StringComparison.Ordinal);
        Assert.Contains("[global::System.Diagnostics.CodeAnalysis.SuppressMessage(\"Performance\", \"CA1822:Mark members as static\"", generated, StringComparison.Ordinal);
        Assert.Contains("AsNoTracking(Rows())", generated, StringComparison.Ordinal);
        Assert.Contains("FirstOrDefaultAsync(Rows(), entity => entity.Id.Equals(id), cancellationToken)", generated, StringComparison.Ordinal);
        Assert.Contains("context.Set<global::Item>().Remove(existing);", generated, StringComparison.Ordinal);
    }

    [Fact]
    public void VersionNamedOnTheRepositoryIsTheTokenTheUpdateChecksAndNoInsertMustWrite()
    {
        string source = Usings + """
            public sealed class Plain
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public int Stamp { get; set; }
            }

            public sealed record PlainContract(int Id, string Name);
            public sealed record PlainValues(string Name);

            [GeneratedRepository(typeof(Plain), Version = nameof(Plain.Stamp))]
            internal sealed partial class PlainRepository(DbContext context) : IAdd<PlainContract, PlainValues>, IUpdateById<PlainContract, int, PlainValues, int>;
            """;

        string generated = GeneratedAndCompiled(source);

        Assert.Contains("entry.Property(entity => entity.Stamp).OriginalValue = expectedVersion;", generated, StringComparison.Ordinal);
        Assert.Contains("if (entity.FindProperty(\"Stamp\") is not { IsConcurrencyToken: true })", generated, StringComparison.Ordinal);
    }
}
