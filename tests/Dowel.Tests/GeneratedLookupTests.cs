using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dowel.Tests;

// Runs the generated reads of several rows by primary key and of one row by alternate key, on a column that holds
// no key for some rows.
public class GeneratedLookupTests : IDisposable
{
    private const int MissingPallet = 404;
    private const int LastSerial = 9003;

    private readonly TestDatabase _database = TestDatabase.Open();
    private readonly int _first;
    private readonly int _last;

    public GeneratedLookupTests()
    {
        using PalletContext context = NewContext();
        context.Database.EnsureCreated();
        _first = Seed(context, 9001, "Bolts");
        Seed(context, null, "Nuts");
        _last = Seed(context, LastSerial, "Pins");
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task RowsAreReadByTheirKeysInKeyOrderWithMissingAndRepeatedKeysLeftOut()
    {
        await using PalletContext context = NewContext();
        IGetByIds<PalletContract, int> pallets = new PalletRepository(context);

        IReadOnlyList<PalletContract> read = await pallets.GetAsync([_last, MissingPallet, _first, _last], Cancellation);

        Assert.True(_first < _last);
        Assert.Equal([new PalletContract(_first, "Bolts"), new PalletContract(_last, "Pins")], read);
    }

    [Fact]
    public async Task EmptyKeyListReadsNoRow()
    {
        await using PalletContext context = NewContext();
        IGetByIds<PalletContract, int> pallets = new PalletRepository(context);

        Assert.Empty(await pallets.GetAsync([], Cancellation));
    }

    [Fact]
    public async Task RowIsReadByTheAlternateKeyItCarries()
    {
        await using PalletContext context = NewContext();
        IGetByAlternateKey<PalletContract, int> pallets = new PalletRepository(context);

        Assert.Equal(new PalletContract(_last, "Pins"), await pallets.GetAsync(LastSerial, Cancellation));
        Assert.Null(await pallets.GetAsync(MissingPallet, Cancellation));
    }

    [Fact]
    public async Task AlternateKeyReadDoesNotSeeAnUpsertTheContextHasNotSaved()
    {
        const int StagedSerial = 9004;
        await using PalletContext context = NewContext();
        PalletRepository pallets = new(context);
        await ((IUpsertByAlternateKey<PalletContract, int, PalletValues>)pallets).UpsertAsync(StagedSerial, new PalletValues("Hooks"), Cancellation);
        IGetByAlternateKey<PalletContract, int> lookup = pallets;

        Assert.Null(await lookup.GetAsync(StagedSerial, Cancellation));
        await context.SaveChangesAsync(Cancellation);
        Assert.Equal("Hooks", (await lookup.GetAsync(StagedSerial, Cancellation))?.Label);
    }

    private static int Seed(PalletContext context, int? serial, string label)
    {
        Pallet pallet = new() { Serial = serial, Label = label };
        context.Add(pallet);
        context.SaveChanges();
        return pallet.Id;
    }

    private PalletContext NewContext()
    {
        return new PalletContext(_database.Builder<PalletContext>().Options);
    }
}

internal sealed class Pallet
{
    public int Id { get; set; }

    public int? Serial { get; set; }

    public string Label { get; set; } = string.Empty;
}

internal sealed record PalletContract(int Id, string Label);

internal sealed record PalletValues(string Label);

internal sealed class PalletContext(DbContextOptions<PalletContext> options) : DbContext(options)
{
    public DbSet<Pallet> Pallets => Set<Pallet>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Pallet>().HasIndex(pallet => pallet.Serial).IsUnique();
    }
}

[GeneratedRepository(typeof(Pallet))]
[AlternateKey(nameof(Pallet.Serial))]
internal sealed partial class PalletRepository(PalletContext context) :
    IGetByIds<PalletContract, int>,
    IGetByAlternateKey<PalletContract, int>,
    IUpsertByAlternateKey<PalletContract, int, PalletValues>;
