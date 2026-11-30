using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dowel.Tests;

// Runs what only SQL Server does: a rowversion token the database issues on every write, and a string alternate key
// the database compares by a case-insensitive collation. Each test is skipped unless the tests run on SQL Server.
public class GeneratedSqlServerTests : IDisposable
{
    private const string OnlyOnSqlServer = "Runs when " + TestDatabase.SqlServerVariable + " holds a SQL Server connection string.";
    private const string Code = "led-7";
    private const string First = "First";
    private const string Second = "Second";
    private const string Third = "Third";

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedSqlServerTests()
    {
        using LedgerContext context = NewContext();
        context.Database.EnsureCreated();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task UpdateWithTheRowVersionReadIsAppliedAndAnOlderOneIsRefused()
    {
        Assert.SkipUnless(_database.IsSqlServer, OnlyOnSqlServer);
        LedgerContract added = await UpsertAndReadAsync(Code, First);

        await UpdateAndSaveAsync(added, new LedgerValues(Second));
        LedgerContract updated = await ReadAsync(added.Id);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => UpdateAndSaveAsync(added, new LedgerValues(Third)));

        Assert.Equal(Second, updated.Title);
        Assert.NotEqual(added.Version, updated.Version);
        Assert.Equal(Second, (await ReadAsync(added.Id)).Title);
    }

    [Fact]
    public async Task PatchThatSetsNothingComparesTheRowVersionByContent()
    {
        Assert.SkipUnless(_database.IsSqlServer, OnlyOnSqlServer);
        LedgerContract added = await UpsertAndReadAsync(Code, First);
        await UpdateAndSaveAsync(added, new LedgerValues(Second));
        LedgerContract current = await ReadAsync(added.Id);

        await using LedgerContext context = NewContext();
        IUpdateById<LedgerContract, int, LedgerPatch, byte[]> ledgers = new LedgerRepository(context);

        Assert.True(await ledgers.UpdateAsync(added.Id, new LedgerPatch(), [.. current.Version], Cancellation));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ledgers.UpdateAsync(added.Id, new LedgerPatch(), added.Version, Cancellation));
    }

    [Fact]
    public async Task UpsertFindsASavedStringKeyThatDiffersOnlyByCase()
    {
        Assert.SkipUnless(_database.IsSqlServer, OnlyOnSqlServer);
        LedgerContract added = await UpsertAndReadAsync(Code, First);

        LedgerContract again = await UpsertAndReadAsync(Code.ToUpperInvariant(), Second);

        Assert.Equal((added.Id, Second), (again.Id, again.Title));
    }

    private LedgerContext NewContext()
    {
        return new LedgerContext(_database.Builder<LedgerContext>().Options);
    }

    private async Task<LedgerContract> UpsertAndReadAsync(string code, string title)
    {
        await using LedgerContext context = NewContext();
        IUpsertByAlternateKey<LedgerContract, string, LedgerValues> ledgers = new LedgerRepository(context);
        await ledgers.UpsertAsync(code, new LedgerValues(title), Cancellation);
        await context.SaveChangesAsync(Cancellation);
        int id = await context.Ledgers.Where(ledger => ledger.Code == code).Select(ledger => ledger.Id).SingleAsync(Cancellation);
        return await ReadAsync(id);
    }

    private async Task UpdateAndSaveAsync(LedgerContract read, LedgerValues values)
    {
        await using LedgerContext context = NewContext();
        IUpdateById<LedgerContract, int, LedgerValues, byte[]> ledgers = new LedgerRepository(context);
        Assert.True(await ledgers.UpdateAsync(read.Id, values, read.Version, Cancellation));
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<LedgerContract> ReadAsync(int id)
    {
        await using LedgerContext context = NewContext();
        IGetById<LedgerContract, int> ledgers = new LedgerRepository(context);
        return await ledgers.GetAsync(id, Cancellation) ?? throw new InvalidOperationException($"Ledger {id} was not found.");
    }
}

internal sealed class Ledger
{
    public int Id { get; set; }

    public string? Code { get; set; }

    public string Title { get; set; } = string.Empty;

    [Timestamp]
    public byte[] Version { get; set; } = [];
}

internal sealed record LedgerContract(int Id, string Title, byte[] Version);

internal sealed record LedgerValues(string Title);

internal sealed class LedgerPatch
{
    public Optional<string> Title { get; init; }
}

internal sealed class LedgerContext(DbContextOptions<LedgerContext> options) : DbContext(options)
{
    public DbSet<Ledger> Ledgers => Set<Ledger>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ledger>().HasIndex(ledger => ledger.Code).IsUnique();
    }
}

[GeneratedRepository(typeof(Ledger))]
[AlternateKey(nameof(Ledger.Code))]
internal sealed partial class LedgerRepository(LedgerContext context) :
    IGetById<LedgerContract, int>,
    IUpdateById<LedgerContract, int, LedgerValues, byte[]>,
    IUpdateById<LedgerContract, int, LedgerPatch, byte[]>,
    IUpsertByAlternateKey<LedgerContract, string, LedgerValues>;
