using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Dowel.Tests;

// Runs generated updates on SQLite in memory: two updates of one repository that write different columns, and a
// patch whose Optional values are written only when they are set.
public class GeneratedUpdateTests : IDisposable
{
    private const int StoredVersion = 2;
    private const int StaleVersion = 1;
    private const string StoredTitle = "Planning";
    private const int StoredStart = 9;
    private const string NewTitle = "Review";
    private const int NewStart = 14;

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedUpdateTests()
    {
        using UpdateContext context = NewContext();
        context.Database.EnsureCreated();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task EachUpdateWritesOnlyItsOwnColumns()
    {
        int id = await SeedAsync();

        await SaveAsync(meetings => Updates<Rename>(meetings).UpdateAsync(id, new Rename(NewTitle), StoredVersion, Cancellation));
        Meeting renamed = await ReadAsync(id);
        await SaveAsync(meetings => Updates<Reschedule>(meetings).UpdateAsync(id, new Reschedule(NewStart), StoredVersion, Cancellation));
        Meeting rescheduled = await ReadAsync(id);

        Assert.Equal((NewTitle, StoredStart), (renamed.Title, renamed.StartsAt));
        Assert.Equal((NewTitle, NewStart), (rescheduled.Title, rescheduled.StartsAt));
    }

    [Fact]
    public async Task EachUpdateIsRefusedWithAStaleVersion()
    {
        int id = await SeedAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => SaveAsync(meetings => Updates<Rename>(meetings).UpdateAsync(id, new Rename(NewTitle), StaleVersion, Cancellation)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => SaveAsync(meetings => Updates<Reschedule>(meetings).UpdateAsync(id, new Reschedule(NewStart), StaleVersion, Cancellation)));

        Meeting stored = await ReadAsync(id);
        Assert.Equal((StoredTitle, StoredStart), (stored.Title, stored.StartsAt));
    }

    [Fact]
    public async Task PatchWritesTheSetValuesAndKeepsTheOthers()
    {
        int id = await SeedAsync();

        await SaveAsync(meetings => Updates<MeetingPatch>(meetings).UpdateAsync(id, new MeetingPatch { Title = NewTitle, Room = null }, StoredVersion, Cancellation));

        Meeting stored = await ReadAsync(id);
        Assert.Equal((NewTitle, StoredStart, (string?)null), (stored.Title, stored.StartsAt, stored.Room));
    }

    [Fact]
    public async Task PatchWithAStaleVersionIsRefusedOnSave()
    {
        int id = await SeedAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            () => SaveAsync(meetings => Updates<MeetingPatch>(meetings).UpdateAsync(id, new MeetingPatch { StartsAt = NewStart }, StaleVersion, Cancellation)));

        Assert.Equal(StoredStart, (await ReadAsync(id)).StartsAt);
    }

    [Fact]
    public async Task EmptyPatchWithAStaleVersionThrowsAtOnce()
    {
        int id = await SeedAsync();
        await using UpdateContext context = NewContext();
        IUpdateById<MeetingContract, int, MeetingPatch, int> meetings = new MeetingRepository(context);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => meetings.UpdateAsync(id, new MeetingPatch(), StaleVersion, Cancellation));
    }

    [Fact]
    public async Task EmptyPatchWithTheCurrentVersionStagesNothing()
    {
        int id = await SeedAsync();
        await using UpdateContext context = NewContext();
        IUpdateById<MeetingContract, int, MeetingPatch, int> meetings = new MeetingRepository(context);

        bool found = await meetings.UpdateAsync(id, new MeetingPatch(), StoredVersion, Cancellation);

        Assert.True(found);
        Assert.False(context.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task EmptyPatchComparesAByteArrayVersionByContent()
    {
        int id;
        await using (UpdateContext seeding = NewContext())
        {
            Shelf shelf = new() { Label = StoredTitle, Stamp = [1, 2, 3] };
            seeding.Shelves.Add(shelf);
            await seeding.SaveChangesAsync(Cancellation);
            id = shelf.Id;
        }

        await using UpdateContext context = NewContext();
        IUpdateById<ShelfContract, int, ShelfPatch, byte[]> shelves = new ShelfRepository(context);

        Assert.True(await shelves.UpdateAsync(id, new ShelfPatch(), [1, 2, 3], Cancellation));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => shelves.UpdateAsync(id, new ShelfPatch(), [1, 2, 4], Cancellation));
    }

    [Fact]
    public async Task PatchOfAMissingRowReportsIt()
    {
        await using UpdateContext context = NewContext();
        IUpdateById<MeetingContract, int, MeetingPatch, int> meetings = new MeetingRepository(context);

        Assert.False(await meetings.UpdateAsync(404, new MeetingPatch { Title = NewTitle }, StoredVersion, Cancellation));
    }

    private static IUpdateById<MeetingContract, int, TValues, int> Updates<TValues>(object repository)
    {
        return (IUpdateById<MeetingContract, int, TValues, int>)repository;
    }

    private UpdateContext NewContext()
    {
        return new UpdateContext(_database.Builder<UpdateContext>().Options);
    }

    private async Task<int> SeedAsync()
    {
        await using UpdateContext context = NewContext();
        Meeting meeting = new() { Title = StoredTitle, StartsAt = StoredStart, Room = "North", Version = StoredVersion };
        context.Meetings.Add(meeting);
        await context.SaveChangesAsync(Cancellation);
        return meeting.Id;
    }

    private async Task SaveAsync(Func<MeetingRepository, Task<bool>> update)
    {
        await using UpdateContext context = NewContext();
        Assert.True(await update(new MeetingRepository(context)));
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<Meeting> ReadAsync(int id)
    {
        await using UpdateContext context = NewContext();
        return await context.Meetings.AsNoTracking().SingleAsync(meeting => meeting.Id == id, Cancellation);
    }
}

internal sealed class Meeting
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public int StartsAt { get; set; }

    public string? Room { get; set; }

    [ConcurrencyCheck]
    public int Version { get; set; }
}

internal sealed record MeetingContract(int Id, string Title);

internal sealed record Rename(string Title);

internal sealed record Reschedule(int StartsAt);

internal sealed class MeetingPatch
{
    public Optional<string> Title { get; init; }

    public Optional<int> StartsAt { get; init; }

    public Optional<string?> Room { get; init; }
}

internal sealed class Shelf
{
    public int Id { get; set; }

    public string Label { get; set; } = string.Empty;

    [ConcurrencyCheck]
    public byte[] Stamp { get; set; } = [];
}

internal sealed record ShelfContract(int Id, string Label);

internal sealed class ShelfPatch
{
    public Optional<string> Label { get; init; }
}

internal sealed class UpdateContext(DbContextOptions<UpdateContext> options) : DbContext(options)
{
    public DbSet<Meeting> Meetings => Set<Meeting>();

    public DbSet<Shelf> Shelves => Set<Shelf>();
}

[GeneratedRepository(typeof(Meeting))]
internal sealed partial class MeetingRepository(UpdateContext context) :
    IUpdateById<MeetingContract, int, Rename, int>,
    IUpdateById<MeetingContract, int, Reschedule, int>,
    IUpdateById<MeetingContract, int, MeetingPatch, int>;

[GeneratedRepository(typeof(Shelf))]
internal sealed partial class ShelfRepository(UpdateContext context) : IUpdateById<ShelfContract, int, ShelfPatch, byte[]>;
