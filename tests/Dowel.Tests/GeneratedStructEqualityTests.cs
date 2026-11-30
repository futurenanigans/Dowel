using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dowel.Tests;

// Runs the generated alternate key lookups and the filter equality condition on SQLite in memory for a column whose
// type is a struct that declares no == operator and is stored through a value converter, where the column can be null
// and where it cannot.
public class GeneratedStructEqualityTests : IDisposable
{
    private const int North = 1;
    private const int South = 2;
    private const int FirstPage = 1;
    private const int PageSize = 10;
    private const string Original = "Original";
    private const string Other = "Other";
    private const string Replaced = "Replaced";
    private const string Untracked = "Untracked";

    private static readonly Code s_tracked = new() { V = 70 };
    private static readonly Code s_other = new() { V = 71 };

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedStructEqualityTests()
    {
        using ParcelContext context = NewContext();
        context.Database.EnsureCreated();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task UpsertOfAStoredKeyChangesThatRowAndInsertsNoSecondOne()
    {
        await UpsertAndSaveAsync(s_tracked, Values(Original, North));
        await UpsertAndSaveAsync(s_other, Values(Other, North));

        await UpsertAndSaveAsync(s_tracked, Values(Replaced, South));

        Assert.Equal([Replaced, Other], await LabelsAsync(new ParcelFilter(FirstPage, PageSize)));
        Assert.Equal([Replaced], await LabelsAsync(new ParcelFilter(FirstPage, PageSize) { Tracking = s_tracked }));
    }

    [Fact]
    public async Task UpsertOfAKeyStagedInTheSameContextChangesTheStagedRowAndPassesOverAStagedRowWithoutAKey()
    {
        await using (ParcelContext context = NewContext())
        {
            IUpsertByAlternateKey<ParcelContract, Code, ParcelValues> parcels = new ParcelRepository(context);
            context.Parcels.Add(new Parcel { Tracking = null, Depot = Depot(North), Label = Untracked });
            await parcels.UpsertAsync(s_tracked, Values(Original, North), Cancellation);

            await parcels.UpsertAsync(s_tracked, Values(Replaced, South), Cancellation);
            await context.SaveChangesAsync(Cancellation);
        }

        Assert.Equal([Untracked, Replaced], await LabelsAsync(new ParcelFilter(FirstPage, PageSize)));
    }

    [Fact]
    public async Task DeleteByAlternateKeyRemovesOnlyTheRowThatCarriesTheKey()
    {
        await UpsertAndSaveAsync(s_tracked, Values(Original, North));
        await UpsertAndSaveAsync(s_other, Values(Other, North));
        bool deleted;
        bool deletedAgain;
        await using (ParcelContext context = NewContext())
        {
            IDeleteByAlternateKey<ParcelContract, Code> parcels = new ParcelRepository(context);

            deleted = await parcels.DeleteAsync(s_tracked, Cancellation);
            await context.SaveChangesAsync(Cancellation);
            deletedAgain = await parcels.DeleteAsync(s_tracked, Cancellation);
        }

        Assert.True(deleted);
        Assert.False(deletedAgain);
        Assert.Equal([Other], await LabelsAsync(new ParcelFilter(FirstPage, PageSize)));
    }

    [Fact]
    public async Task EqualityOnAStructColumnMatchesTheSetValueAndASetNullMatchesTheRowsWithoutOne()
    {
        await UpsertAndSaveAsync(s_tracked, Values("Northern", North));
        await UpsertAndSaveAsync(s_other, Values("Southern", South));
        await using (ParcelContext context = NewContext())
        {
            context.Parcels.Add(new Parcel { Tracking = null, Depot = Depot(South), Label = Untracked });
            await context.SaveChangesAsync(Cancellation);
        }

        Assert.Equal(["Southern", Untracked], await LabelsAsync(new ParcelFilter(FirstPage, PageSize) { Depot = Depot(South) }));
        Assert.Equal(["Southern"], await LabelsAsync(new ParcelFilter(FirstPage, PageSize) { Tracking = s_other }));
        Assert.Equal([Untracked], await LabelsAsync(new ParcelFilter(FirstPage, PageSize) { Tracking = null }));
    }

    private static Code Depot(int number)
    {
        return new Code { V = number };
    }

    private static ParcelValues Values(string label, int depot)
    {
        return new ParcelValues(label, Depot(depot));
    }

    private ParcelContext NewContext()
    {
        return new ParcelContext(_database.Builder<ParcelContext>().Options);
    }

    private async Task UpsertAndSaveAsync(Code tracking, ParcelValues values)
    {
        await using ParcelContext context = NewContext();
        IUpsertByAlternateKey<ParcelContract, Code, ParcelValues> parcels = new ParcelRepository(context);
        await parcels.UpsertAsync(tracking, values, Cancellation);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<string[]> LabelsAsync(ParcelFilter filter)
    {
        await using ParcelContext context = NewContext();
        IGetFilteredPage<ParcelContract, ParcelFilter> parcels = new ParcelRepository(context);
        PagedResult<ParcelContract> page = await parcels.ListAsync(filter, Cancellation);
        return [.. page.Items.Select(parcel => parcel.Label)];
    }
}

internal readonly struct Code
{
    public int V { get; init; }
}

internal sealed class Parcel
{
    public int Id { get; set; }

    public Code? Tracking { get; set; }

    public Code Depot { get; set; }

    public string Label { get; set; } = string.Empty;
}

internal sealed record ParcelContract(int Id, string Label);

internal sealed record ParcelValues(string Label, Code Depot);

internal sealed record ParcelFilter(int Page, int PageSize) : IPagedRequest
{
    public Optional<Code?> Tracking { get; init; }

    public Optional<Code> Depot { get; init; }
}

internal sealed class ParcelContext(DbContextOptions<ParcelContext> options) : DbContext(options)
{
    public DbSet<Parcel> Parcels => Set<Parcel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Parcel>().Property(parcel => parcel.Tracking).HasConversion(code => code!.Value.V, number => new Code { V = number });
        modelBuilder.Entity<Parcel>().Property(parcel => parcel.Depot).HasConversion(code => code.V, number => new Code { V = number });
    }
}

[GeneratedRepository(typeof(Parcel))]
[AlternateKey(nameof(Parcel.Tracking))]
internal sealed partial class ParcelRepository(ParcelContext context) :
    IUpsertByAlternateKey<ParcelContract, Code, ParcelValues>,
    IDeleteByAlternateKey<ParcelContract, Code>,
    IGetFilteredPage<ParcelContract, ParcelFilter>;
