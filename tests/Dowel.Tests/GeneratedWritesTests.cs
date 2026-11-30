using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace Dowel.Tests;

// Runs the generated writes: what an insert returns, when a staged change reaches the database, what a rollback
// undoes, and how a stale version is refused. A SQL Server rowversion token is run by GeneratedSqlServerTests.
public class GeneratedWritesTests : IDisposable
{
    private const int FirstRevision = 1;

    private const int LaterRevision = 2;

    private const int StagedExternalId = 11;

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedWritesTests()
    {
        using NoteContext context = NewContext();
        context.Database.EnsureCreated();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task AddReturnsTheRowWithTheKeyTheDatabaseGenerated()
    {
        NoteContract added = await AddCommittedAsync("First");

        Assert.True(added.Id > 0);
        Assert.Equal(added, await ReadAsync(added.Id));
    }

    [Fact]
    public async Task AddWithoutATransactionIsRefusedAndWritesNothing()
    {
        await using NoteContext context = NewContext();
        IAdd<NoteContract, NoteValues> notes = new NoteRepository(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => notes.AddAsync(new NoteValues("First", 1), Cancellation));

        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task AddSendsEveryStagedChangeAndARollbackUndoesAllOfThem()
    {
        int sentBeforeTheRollback;
        await using (NoteContext context = NewContext())
        {
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(Cancellation);
            NoteRepository repository = new(context);
            IUpsertByAlternateKey<NoteContract, int, NoteValues> upserts = repository;
            IAdd<NoteContract, NoteValues> adds = repository;
            await upserts.UpsertAsync(70, new NoteValues("Staged", 1), Cancellation);

            await adds.AddAsync(new NoteValues("Added", 1), Cancellation);
            sentBeforeTheRollback = await context.Notes.AsNoTracking().CountAsync(Cancellation);
            await transaction.RollbackAsync(Cancellation);
        }

        Assert.Equal(2, sentBeforeTheRollback);
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task UpdateAppliesWithTheVersionReadAndIsRefusedWithAnOlderOne()
    {
        NoteContract added = await AddCommittedAsync("First");

        bool found = await UpdateFirstRevisionAndSaveAsync(added.Id, new NoteValues("Second", LaterRevision));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => UpdateFirstRevisionAndSaveAsync(added.Id, new NoteValues("Third", 3)));

        Assert.True(found);
        Assert.Equal(new NoteContract(added.Id, "Second", LaterRevision), await ReadAsync(added.Id));
    }

    [Fact]
    public async Task UpdateOfAMissingRowReportsItAndStagesNothing()
    {
        await using NoteContext context = NewContext();
        IUpdateById<NoteContract, int, NoteValues, int> notes = new NoteRepository(context);

        bool found = await notes.UpdateAsync(404, new NoteValues("None", 1), 1, Cancellation);

        Assert.False(found);
        Assert.False(context.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task UpsertOfAKeyStagedByAnEarlierUpsertChangesTheStagedRow()
    {
        await using (NoteContext context = NewContext())
        {
            IUpsertByAlternateKey<NoteContract, int, NoteValues> notes = new NoteRepository(context);
            await notes.UpsertAsync(7, new NoteValues("First", 1), Cancellation);

            await notes.UpsertAsync(7, new NoteValues("Second", LaterRevision), Cancellation);
            await context.SaveChangesAsync(Cancellation);
        }

        Assert.Equal(new NoteValues("Second", LaterRevision), Assert.Single(await ReadByExternalIdAsync(7)));
    }

    [Fact]
    public async Task UpsertOfAKeyStagedForDeletionKeepsTheRowWithTheNewValues()
    {
        await UpsertAndSaveAsync(9, new NoteValues("Original", 1));
        bool deleted;
        await using (NoteContext context = NewContext())
        {
            NoteRepository repository = new(context);
            IDeleteByAlternateKey<NoteContract, int> deletes = repository;
            IUpsertByAlternateKey<NoteContract, int, NoteValues> upserts = repository;
            deleted = await deletes.DeleteAsync(9, Cancellation);

            await upserts.UpsertAsync(9, new NoteValues("Replacement", LaterRevision), Cancellation);
            await context.SaveChangesAsync(Cancellation);
        }

        Assert.True(deleted);
        Assert.Equal(new NoteValues("Replacement", LaterRevision), Assert.Single(await ReadByExternalIdAsync(9)));
    }

    [Fact]
    public async Task DeleteOfAKeyStagedByAnEarlierUpsertReportsItAndInsertsNothing()
    {
        bool deleted;
        await using (NoteContext context = NewContext())
        {
            NoteRepository repository = new(context);
            IUpsertByAlternateKey<NoteContract, int, NoteValues> upserts = repository;
            IDeleteByAlternateKey<NoteContract, int> deletes = repository;
            await upserts.UpsertAsync(StagedExternalId, new NoteValues("Staged", 1), Cancellation);

            deleted = await deletes.DeleteAsync(StagedExternalId, Cancellation);
            await context.SaveChangesAsync(Cancellation);
        }

        Assert.True(deleted);
        Assert.Empty(await ReadByExternalIdAsync(StagedExternalId));
    }

    [Fact]
    public async Task UpsertAfterADeleteOfAKeyStagedByAnEarlierUpsertInsertsOneRowWithTheLastValues()
    {
        bool deleted;
        await using (NoteContext context = NewContext())
        {
            NoteRepository repository = new(context);
            IUpsertByAlternateKey<NoteContract, int, NoteValues> upserts = repository;
            IDeleteByAlternateKey<NoteContract, int> deletes = repository;
            await upserts.UpsertAsync(StagedExternalId, new NoteValues("First", 1), Cancellation);
            deleted = await deletes.DeleteAsync(StagedExternalId, Cancellation);

            await upserts.UpsertAsync(StagedExternalId, new NoteValues("Second", LaterRevision), Cancellation);
            await context.SaveChangesAsync(Cancellation);
        }

        Assert.True(deleted);
        Assert.Equal(new NoteValues("Second", LaterRevision), Assert.Single(await ReadByExternalIdAsync(StagedExternalId)));
    }

    private NoteContext NewContext()
    {
        return new NoteContext(_database.Builder<NoteContext>().Options);
    }

    private async Task UpsertAndSaveAsync(int externalId, NoteValues values)
    {
        await using NoteContext context = NewContext();
        IUpsertByAlternateKey<NoteContract, int, NoteValues> notes = new NoteRepository(context);
        await notes.UpsertAsync(externalId, values, Cancellation);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<NoteValues[]> ReadByExternalIdAsync(int externalId)
    {
        await using NoteContext context = NewContext();
        return await context.Notes
            .Where(note => note.ExternalId == externalId)
            .Select(note => new NoteValues(note.Text, note.Revision))
            .ToArrayAsync(Cancellation);
    }

    private async Task<NoteContract> AddCommittedAsync(string text)
    {
        await using NoteContext context = NewContext();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(Cancellation);
        IAdd<NoteContract, NoteValues> notes = new NoteRepository(context);
        NoteContract added = await notes.AddAsync(new NoteValues(text, 1), Cancellation);
        await transaction.CommitAsync(Cancellation);
        return added;
    }

    private async Task<bool> UpdateFirstRevisionAndSaveAsync(int id, NoteValues values)
    {
        await using NoteContext context = NewContext();
        IUpdateById<NoteContract, int, NoteValues, int> notes = new NoteRepository(context);
        bool found = await notes.UpdateAsync(id, values, FirstRevision, Cancellation);
        await context.SaveChangesAsync(Cancellation);
        return found;
    }

    private async Task<NoteContract?> ReadAsync(int id)
    {
        await using NoteContext context = NewContext();
        IGetById<NoteContract, int> notes = new NoteRepository(context);
        return await notes.GetAsync(id, Cancellation);
    }

    private async Task<int> CountAsync()
    {
        await using NoteContext context = NewContext();
        return await context.Notes.CountAsync(Cancellation);
    }
}

internal sealed class Note
{
    public int Id { get; set; }

    public int? ExternalId { get; set; }

    public string Text { get; set; } = string.Empty;

    [ConcurrencyCheck]
    public int Revision { get; set; }
}

internal sealed record NoteContract(int Id, string Text, int Revision);

internal sealed record NoteValues(string Text, int Revision);

internal sealed class NoteContext(DbContextOptions<NoteContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();
}

[GeneratedRepository(typeof(Note))]
[AlternateKey(nameof(Note.ExternalId))]
internal sealed partial class NoteRepository(NoteContext context) :
    IGetById<NoteContract, int>,
    IAdd<NoteContract, NoteValues>,
    IUpdateById<NoteContract, int, NoteValues, int>,
    IUpsertByAlternateKey<NoteContract, int, NoteValues>,
    IDeleteByAlternateKey<NoteContract, int>;
