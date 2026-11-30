using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Dowel.Tests;

// Runs the generated filtered page and count on SQLite in memory with the SQL each one sent recorded: every kind of
// condition, a condition through a [MapColumn] path, the sort with its primary key tiebreak, and the count.
public class GeneratedFilterTests : IDisposable
{
    private const int Crash = 1;
    private const int Typo = 2;
    private const int Slow = 3;
    private const int Leak = 4;
    private const int Glitch = 5;
    private const int MissingIssue = 404;
    private const int SmallEstimate = 3;
    private const int MediumEstimate = 5;
    private const int LargeEstimate = 8;
    private const int FirstPage = 1;
    private const int SecondPage = 2;
    private const int TwoPerPage = 2;
    private const int PageSize = 10;

    private readonly TestDatabase _database = TestDatabase.Open();
    private readonly List<string> _commands = [];

    public GeneratedFilterTests()
    {
        using IssueContext context = NewContext();
        context.Database.EnsureCreated();
        Team core = new() { Name = "Core" };
        Team web = new() { Name = "Web" };
        context.AddRange(
            new Issue { Id = Crash, Title = "Crash", Severity = Severity.High, Assignee = "ada", Estimate = MediumEstimate, Team = core },
            new Issue { Id = Typo, Title = "Typo", Severity = Severity.Low, Assignee = null, Estimate = null, Team = web },
            new Issue { Id = Slow, Title = "Slow", Severity = Severity.Normal, Assignee = "bo", Estimate = SmallEstimate, Team = core },
            new Issue { Id = Leak, Title = "Leak", Severity = Severity.High, Assignee = null, Estimate = LargeEstimate, Team = web },
            new Issue { Id = Glitch, Title = "Glitch", Severity = Severity.Low, Assignee = "ada", Estimate = SmallEstimate, Team = core });
        context.SaveChanges();
        _commands.Clear();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task UnsetFilterSendsNoConditionAndReadsInKeyOrder()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize));

        Assert.Equal([Crash, Typo, Slow, Leak, Glitch], Ids(page));
        Assert.Equal(Ids(page).Length, page.TotalCount);
        Assert.DoesNotContain(_commands, command => command.Contains("WHERE", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EqualityMatchesTheSetValue()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { Severity = Severity.High });

        Assert.Equal([Crash, Leak], Ids(page));
        Assert.Equal(Ids(page).Length, page.TotalCount);
    }

    [Fact]
    public async Task SetNullMatchesTheRowsWhoseColumnIsNull()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { Assignee = null });

        Assert.Equal([Typo, Leak], Ids(page));
        Assert.Contains(_commands, command => command.Contains("IS NULL", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnyOfMatchesEachListedValue()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { Id = new[] { Slow, Crash, MissingIssue } });

        Assert.Equal([Crash, Slow], Ids(page));
    }

    [Fact]
    public async Task EmptyAnyOfListMatchesNoRow()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { Id = Array.Empty<int>() });

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task NullAnyOfListIsRefusedBeforeAnyQuery()
    {
        IssueFilter filter = new(FirstPage, PageSize) { Id = new Optional<IReadOnlyList<int>>(null!) };

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => ListAsync(filter));

        Assert.Contains(nameof(IssueFilter.Id), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_commands);
    }

    [Fact]
    public async Task ConditionFollowsTheMappedPathThroughANavigation()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { TeamName = "Web" });

        Assert.Equal([Typo, Leak], Ids(page));
    }

    [Theory]
    [InlineData(SortDirection.Ascending, new[] { Typo, Glitch, Slow, Crash, Leak })]
    [InlineData(SortDirection.Descending, new[] { Crash, Leak, Slow, Typo, Glitch })]
    public async Task SortOrdersByTheColumnThenByKeyAscending(SortDirection direction, int[] expected)
    {
        IssueFilter filter = new(FirstPage, PageSize) { Sort = new SortOrder<IssueColumn>(IssueColumn.Severity, direction) };

        PagedResult<IssueContract> page = await ListAsync(filter);

        Assert.Equal(expected, Ids(page));
    }

    [Fact]
    public async Task SortedPagesSplitEqualValuesByKey()
    {
        IssueFilter filter = new(FirstPage, TwoPerPage) { Sort = new SortOrder<IssueColumn>(IssueColumn.TeamName, SortDirection.Ascending) };

        PagedResult<IssueContract> second = await ListAsync(filter with { Page = SecondPage });

        Assert.Equal([Glitch, Typo], Ids(second));
    }

    [Theory]
    [InlineData(SmallEstimate, null, new[] { Crash, Slow, Leak, Glitch })]
    [InlineData(null, SmallEstimate, new[] { Slow, Glitch })]
    [InlineData(SmallEstimate, MediumEstimate, new[] { Crash, Slow, Glitch })]
    [InlineData(LargeEstimate, SmallEstimate, new int[0])]
    public async Task RangeIncludesBothBoundsAndLeavesOutNull(int? min, int? max, int[] expected)
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { Estimate = new ValueRange<int>(min, max) });

        Assert.Equal(expected, Ids(page));
    }

    [Fact]
    public async Task RangeWithNeitherBoundSendsNoCondition()
    {
        PagedResult<IssueContract> page = await ListAsync(new IssueFilter(FirstPage, PageSize) { Estimate = new ValueRange<int>(null, null) });

        Assert.Equal([Crash, Typo, Slow, Leak, Glitch], Ids(page));
        Assert.DoesNotContain(_commands, command => command.Contains("WHERE", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RangeOverAnEnumColumnComparesItsValues()
    {
        await using IssueContext context = NewContext();
        IGetFilteredPage<IssueContract, SeverityFilter> issues = new IssueRepository(context);

        PagedResult<IssueContract> page = await issues.ListAsync(
            new SeverityFilter(FirstPage, PageSize) { Severity = new ValueRange<Severity>(Severity.Normal, null) },
            Cancellation);

        Assert.Equal([Crash, Slow, Leak], Ids(page));
    }

    [Fact]
    public async Task ConditionAnInterfaceFilterInheritsFromABaseInterfaceIsApplied()
    {
        await using IssueContext context = NewContext();
        IGetFilteredPage<IssueContract, ITeamSeverityFilter> issues = new IssueRepository(context);

        PagedResult<IssueContract> page = await issues.ListAsync(
            new TeamSeverityFilter(FirstPage, PageSize) { TeamName = "Core", Severity = Severity.High },
            Cancellation);

        Assert.Equal([Crash], Ids(page));
    }

    [Fact]
    public async Task CountMatchesTheFilteredTotalAndSendsNoOrdering()
    {
        IssueFilter filter = new(FirstPage, PageSize) { Severity = Severity.Low, Sort = new SortOrder<IssueColumn>(IssueColumn.Title, SortDirection.Descending) };
        PagedResult<IssueContract> page = await ListAsync(filter);
        _commands.Clear();

        await using IssueContext context = NewContext();
        ICountFiltered<IssueContract, IssueFilter> issues = new IssueRepository(context);
        int count = await issues.CountAsync(filter, Cancellation);

        Assert.Equal([Typo, Glitch], Ids(page));
        Assert.Equal(page.TotalCount, count);
        Assert.DoesNotContain(_commands, command => command.Contains("ORDER BY", StringComparison.Ordinal));
    }

    private static int[] Ids(PagedResult<IssueContract> page)
    {
        return [.. page.Items.Select(issue => issue.Id)];
    }

    private async Task<PagedResult<IssueContract>> ListAsync(IssueFilter filter)
    {
        await using IssueContext context = NewContext();
        IGetFilteredPage<IssueContract, IssueFilter> issues = new IssueRepository(context);
        return await issues.ListAsync(filter, Cancellation);
    }

    private IssueContext NewContext()
    {
        return new IssueContext(_database.Builder<IssueContext>()
            .LogTo(_commands.Add, [RelationalEventId.CommandExecuted])
            .Options);
    }
}

internal enum Severity
{
    Low,
    Normal,
    High,
}

internal enum IssueColumn
{
    Title,
    Severity,
    TeamName,
}

internal sealed class Team
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class Issue
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public Severity Severity { get; set; }

    public string? Assignee { get; set; }

    public int? Estimate { get; set; }

    public int TeamId { get; set; }

    public Team Team { get; set; } = null!;
}

internal sealed record IssueContract(int Id, string Title, Severity Severity, string? Assignee, int? Estimate, string TeamName);

internal sealed record IssueFilter(int Page, int PageSize) : IPagedRequest
{
    public Optional<Severity> Severity { get; init; }

    public Optional<string?> Assignee { get; init; }

    public Optional<IReadOnlyList<int>> Id { get; init; }

    public Optional<string> TeamName { get; init; }

    public Optional<ValueRange<int>> Estimate { get; init; }

    public Optional<SortOrder<IssueColumn>> Sort { get; init; }
}

internal sealed record SeverityFilter(int Page, int PageSize) : IPagedRequest
{
    public Optional<ValueRange<Severity>> Severity { get; init; }
}

internal interface ITeamFilter
{
    Optional<string> TeamName { get; }
}

internal interface ITeamSeverityFilter : ITeamFilter, IPagedRequest
{
    Optional<Severity> Severity { get; }
}

internal sealed record TeamSeverityFilter(int Page, int PageSize) : ITeamSeverityFilter
{
    public Optional<string> TeamName { get; init; }

    public Optional<Severity> Severity { get; init; }
}

internal sealed class IssueContext(DbContextOptions<IssueContext> options) : DbContext(options)
{
    public DbSet<Issue> Issues => Set<Issue>();
}

[GeneratedRepository(typeof(Issue))]
[MapColumn(nameof(IssueContract.TeamName), "Team.Name")]
internal sealed partial class IssueRepository(IssueContext context) :
    IGetFilteredPage<IssueContract, IssueFilter>,
    ICountFiltered<IssueContract, IssueFilter>,
    IGetFilteredPage<IssueContract, SeverityFilter>,
    IGetFilteredPage<IssueContract, ITeamSeverityFilter>;
