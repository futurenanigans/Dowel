using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Dowel;

namespace Dowel.MinSdkConsumer;

internal sealed class NoteEntity
{
    public int Id { get; set; }

    public string Text { get; set; } = "";
}

internal sealed record Note(int Id, string Text);

internal sealed record NoteValues(string Text);

internal sealed class NotesContext(DbContextOptions<NotesContext> options) : DbContext(options)
{
    public DbSet<NoteEntity> Notes => Set<NoteEntity>();
}

[GeneratedRepository(typeof(NoteEntity))]
internal sealed partial class NoteRepository(NotesContext context) : IGetById<Note, int>, IAdd<Note, NoteValues>;

internal static class Program
{
    private static async Task<int> Main()
    {
        await using SqliteConnection connection = new("DataSource=:memory:");
        await connection.OpenAsync();
        DbContextOptions<NotesContext> options = new DbContextOptionsBuilder<NotesContext>().UseSqlite(connection).Options;
        await using NotesContext context = new(options);
        await context.Database.EnsureCreatedAsync();

        NoteRepository repository = new(context);
        IAdd<Note, NoteValues> adds = repository;
        IGetById<Note, int> reads = repository;

        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();
        Note added = await adds.AddAsync(new NoteValues("hello"), CancellationToken.None);
        await transaction.CommitAsync();

        context.ChangeTracker.Clear();
        Note? read = await reads.GetAsync(added.Id, CancellationToken.None);
        if (read != new Note(added.Id, "hello"))
        {
            Console.Error.WriteLine($"FAIL: added {added}, read {read}");
            return 1;
        }

        Console.WriteLine("PASS");
        return 0;
    }
}
