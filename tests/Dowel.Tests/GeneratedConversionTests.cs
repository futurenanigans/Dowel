using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace Dowel.Tests;

// Runs a contract member and a written value whose type converts to the entity property's type only through an
// implicit operator the type declares itself, so the conversion is in the projection EF Core is given and in the
// assignment a write makes.
public class GeneratedConversionTests : IDisposable
{
    private const int Heavy = 1200;
    private const int Light = 300;
    private const int PageSize = 10;

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedConversionTests()
    {
        using CrateContext context = NewContext();
        context.Database.EnsureCreated();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task ValueWithAnImplicitOperatorIsWrittenToItsColumnAndReadBack()
    {
        CrateContract added = await AddAsync(Heavy);

        await using CrateContext context = NewContext();
        IGetById<CrateContract, int> crates = new CrateRepository(context);

        Assert.Equal(new Grams(Heavy), added.Weight);
        Assert.Equal(Heavy, await context.Crates.Select(crate => crate.Weight).SingleAsync(Cancellation));
        Assert.Equal(new CrateContract(added.Id, new Grams(Heavy)), await crates.GetAsync(added.Id, Cancellation));
    }

    [Fact]
    public async Task PageReadsEveryRowThroughTheImplicitOperator()
    {
        await AddAsync(Heavy);
        await AddAsync(Light);

        await using CrateContext context = NewContext();
        IGetPage<CrateContract> crates = new CrateRepository(context);
        PagedResult<CrateContract> page = await crates.ListAsync(1, PageSize, Cancellation);

        Assert.Equal([new Grams(Heavy), new Grams(Light)], page.Items.Select(crate => crate.Weight));
    }

    private async Task<CrateContract> AddAsync(int grams)
    {
        await using CrateContext context = NewContext();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(Cancellation);
        IAdd<CrateContract, CrateValues> crates = new CrateRepository(context);
        CrateContract added = await crates.AddAsync(new CrateValues(new Grams(grams)), Cancellation);
        await transaction.CommitAsync(Cancellation);
        return added;
    }

    private CrateContext NewContext()
    {
        return new CrateContext(_database.Builder<CrateContext>().Options);
    }
}

internal readonly record struct Grams(int Value)
{
    public static implicit operator Grams(int value)
    {
        return new Grams(value);
    }

    public static implicit operator int(Grams grams)
    {
        return grams.Value;
    }
}

internal sealed class Crate
{
    public int Id { get; set; }

    public int Weight { get; set; }
}

internal sealed record CrateContract(int Id, Grams Weight);

internal sealed record CrateValues(Grams Weight);

internal sealed class CrateContext(DbContextOptions<CrateContext> options) : DbContext(options)
{
    public DbSet<Crate> Crates => Set<Crate>();
}

[GeneratedRepository(typeof(Crate))]
internal sealed partial class CrateRepository(CrateContext context) :
    IGetById<CrateContract, int>,
    IGetPage<CrateContract>,
    IAdd<CrateContract, CrateValues>;
