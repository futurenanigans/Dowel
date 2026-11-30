using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Dowel.Tests;

// Runs the projection over in-memory rows, and the generated page and key check on SQLite in memory with the SQL each
// one sent recorded.
public class GeneratedRepositoryTests : IDisposable
{
    private const int ExistingPerson = 2;
    private const int PageSize = 3;

    private readonly TestDatabase _database = TestDatabase.Open();
    private readonly List<string> _commands = [];

    public GeneratedRepositoryTests()
    {
        using PeopleContext context = NewContext();
        context.Database.EnsureCreated();
        context.AddRange(People());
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
    public void ProjectionReadsEachContractMemberFromItsColumn()
    {
        PersonContract first = People().AsQueryable().Select(PersonRepository.Projection).First();

        Assert.Equal(new PersonContract(1, "Ada", "Berg", "ada@example.test", 34, 10), first);
    }

    [Theory]
    [InlineData(0, 2, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(int.MaxValue, 2, "page")]
    public async Task PageOutsideTheRangeIsRejectedBeforeAnyQuery(int page, int pageSize, string rejected)
    {
        await using PeopleContext context = NewContext();
        IGetPage<PersonContract> people = new PersonRepository(context);

        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => people.ListAsync(page, pageSize, Cancellation));

        Assert.Equal(rejected, exception.ParamName);
        Assert.Empty(_commands);
    }

    [Fact]
    public async Task FirstPageIsReadWithoutAnOffset()
    {
        PagedResult<PersonContract> first = await ListAsync(page: 1);

        Assert.Equal(People().Take(PageSize).Select(person => person.Id), first.Items.Select(person => person.Id));
        Assert.Equal(People().Length, first.TotalCount);
        Assert.Contains(_commands, command => command.Contains(_database.IsSqlServer ? "TOP" : "LIMIT", StringComparison.Ordinal));
        Assert.DoesNotContain(_commands, command => command.Contains("OFFSET", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LaterPageSkipsTheRowsOfThePagesBeforeIt()
    {
        PagedResult<PersonContract> second = await ListAsync(page: 2);

        Assert.Equal(People().Skip(PageSize).Select(person => person.Id), second.Items.Select(person => person.Id));
        Assert.Equal(People().Length, second.TotalCount);
    }

    [Fact]
    public async Task ExistsTellsAKeyThatHasARowFromOneThatHasNone()
    {
        await using PeopleContext context = NewContext();
        IExistsById<PersonContract, int> people = new PersonRepository(context);

        Assert.True(await people.ExistsAsync(ExistingPerson, Cancellation));
        Assert.False(await people.ExistsAsync(404, Cancellation));
    }

    private static Person[] People()
    {
        return
        [
            new() { Id = 1, FirstName = "Ada", LastName = "Berg", Email = "ada@example.test", Age = 34, DepartmentId = 10 },
            new() { Id = ExistingPerson, FirstName = "Bo", LastName = "Adams", Email = null, Age = 51, DepartmentId = 20 },
            new() { Id = 3, FirstName = "Cy", LastName = "Dahl", Email = "cy@example.test", Age = 19, DepartmentId = null },
            new() { Id = 4, FirstName = "Adrian", LastName = "Eng", Email = "eng@example.test", Age = 42, DepartmentId = 10 },
        ];
    }

    private async Task<PagedResult<PersonContract>> ListAsync(int page)
    {
        await using PeopleContext context = NewContext();
        IGetPage<PersonContract> people = new PersonRepository(context);
        return await people.ListAsync(page, PageSize, Cancellation);
    }

    private PeopleContext NewContext()
    {
        return new PeopleContext(_database.Builder<PeopleContext>()
            .LogTo(_commands.Add, [RelationalEventId.CommandExecuted])
            .Options);
    }
}

internal sealed class Person
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; init; }

    public required string FirstName { get; init; }

    public required string LastName { get; init; }

    public string? Email { get; init; }

    public int Age { get; init; }

    public int? DepartmentId { get; init; }
}

internal sealed record PersonContract(int Id, string GivenName, string LastName, string? Email, int Age, int? DepartmentId);

internal sealed class PeopleContext(DbContextOptions<PeopleContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
}

[GeneratedRepository(typeof(Person))]
[MapColumn(nameof(PersonContract.GivenName), nameof(Person.FirstName))]
internal sealed partial class PersonRepository(PeopleContext context) :
    IGetPage<PersonContract>,
    IExistsById<PersonContract, int>;
