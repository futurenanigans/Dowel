using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

[assembly: Dowel.SetOnSave(typeof(Dowel.Tests.IStamped))]

namespace Dowel.Tests;

// Runs a repository whose key facts live only in OnModelCreating: the concurrency token is named on the repository,
// VerifyModel compares the generator's assumptions with each context's model, and ShapeQuery hides rows from every
// generated read and lookup.
public class GeneratedModelTests : IDisposable
{
    private const int StoredStamp = 3;

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedModelTests()
    {
        using BadgeContext context = NewContext();
        context.Database.EnsureCreated();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void ModelThatConfiguresWhatTheRepositoryAssumesVerifies()
    {
        using BadgeContext context = NewContext();

        BadgeRepository.VerifyModel(context.Model);
    }

    [Fact]
    public void ModelMissingTheTokenTheUniqueKeyAndARequiredColumnIsRefusedWithEachProblem()
    {
        using LooseBadgeContext context = new(_database.Builder<LooseBadgeContext>().Options);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => BadgeRepository.VerifyModel(context.Model));

        Assert.Contains("'Stamp' is not a concurrency token", refused.Message, StringComparison.Ordinal);
        Assert.Contains("'ExternalId' has no unique index or alternate key", refused.Message, StringComparison.Ordinal);
        Assert.Contains("leaves required column 'Code'", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("primary key", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequiredColumnTheContextSetsOnSaveVerifiesWithNoValueInTheModel()
    {
        using ReceiptContext context = new(_database.Builder<ReceiptContext>().Options);

        ReceiptRepository.VerifyModel(context.Model);
    }

    [Fact]
    public void ModelWithAnotherPrimaryKeyIsRefused()
    {
        using RekeyedBadgeContext context = new(_database.Builder<RekeyedBadgeContext>().Options);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => BadgeRepository.VerifyModel(context.Model));

        Assert.Contains("The primary key is not 'Id' alone", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ColumnTheModelSavesOnlyWithTheInsertIsRefusedForEachActionThatWritesItLater()
    {
        using FrozenBadgeContext context = new(_database.Builder<FrozenBadgeContext>().Options);

        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => BadgeRepository.VerifyModel(context.Model));

        Assert.Contains("An update of 'BadgeValues' writes column 'Label'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("An upsert of 'BadgeValues' writes column 'Label'", refused.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'Hidden'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UpdateChecksTheTokenNamedOnTheRepository()
    {
        int id = await SeedAsync(hidden: false);
        await using BadgeContext context = NewContext();
        IUpdateById<BadgeContract, int, BadgeValues, int> badges = new BadgeRepository(context);

        Assert.True(await badges.UpdateAsync(id, new BadgeValues("Renamed", Hidden: false), StoredStamp - 1, Cancellation));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task ShapeQueryHidesRowsFromEveryGeneratedReadAndLookup()
    {
        int visible = await SeedAsync(hidden: false);
        int hidden = await SeedAsync(hidden: true);
        await using BadgeContext context = NewContext();
        BadgeRepository badges = new(context);

        Assert.NotNull(await ((IGetById<BadgeContract, int>)badges).GetAsync(visible, Cancellation));
        Assert.Null(await ((IGetById<BadgeContract, int>)badges).GetAsync(hidden, Cancellation));
        PagedResult<BadgeContract> page = await ((IGetPage<BadgeContract>)badges).ListAsync(1, 10, Cancellation);
        Assert.Equal([visible], page.Items.Select(badge => badge.Id));
        Assert.Equal(1, page.TotalCount);
        Assert.False(await ((IDeleteById<BadgeContract, int>)badges).DeleteAsync(hidden, Cancellation));
    }

    private BadgeContext NewContext()
    {
        return new BadgeContext(_database.Builder<BadgeContext>().Options);
    }

    private async Task<int> SeedAsync(bool hidden)
    {
        await using BadgeContext context = NewContext();
        Badge badge = new() { Label = "Badge", Hidden = hidden, Stamp = StoredStamp };
        context.Badges.Add(badge);
        await context.SaveChangesAsync(Cancellation);
        return badge.Id;
    }
}

internal sealed class Badge
{
    public int Id { get; set; }

    public int? ExternalId { get; set; }

    public string Label { get; set; } = string.Empty;

    public string? Code { get; set; }

    public bool Hidden { get; set; }

    public int Stamp { get; set; }
}

internal sealed record BadgeContract(int Id, string Label);

internal interface IStamped
{
    DateTime CreatedAt { get; set; }
}

internal sealed class Receipt : IStamped
{
    public int Id { get; set; }

    public string Label { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}

internal sealed record ReceiptContract(int Id, string Label);

internal sealed record ReceiptValues(string Label);

internal sealed class ReceiptContext(DbContextOptions<ReceiptContext> options) : DbContext(options)
{
    public DbSet<Receipt> Receipts => Set<Receipt>();
}

[GeneratedRepository(typeof(Receipt))]
internal sealed partial class ReceiptRepository(ReceiptContext context) : IAdd<ReceiptContract, ReceiptValues>;

internal sealed record BadgeValues(string Label, bool Hidden);

internal sealed class BadgeContext(DbContextOptions<BadgeContext> options) : DbContext(options)
{
    public DbSet<Badge> Badges => Set<Badge>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Badge>(badge =>
        {
            badge.Property(entity => entity.Stamp).IsConcurrencyToken();
            badge.HasIndex(entity => entity.ExternalId).IsUnique();
        });
    }
}

internal sealed class LooseBadgeContext(DbContextOptions<LooseBadgeContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Badge>(badge => badge.Property(entity => entity.Code).IsRequired());
    }
}

internal sealed class RekeyedBadgeContext(DbContextOptions<RekeyedBadgeContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Badge>(badge =>
        {
            badge.HasKey(entity => new { entity.Id, entity.Label });
            badge.Property(entity => entity.Stamp).IsConcurrencyToken();
            badge.HasIndex(entity => entity.ExternalId).IsUnique();
        });
    }
}

internal sealed class FrozenBadgeContext(DbContextOptions<FrozenBadgeContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Badge>(badge =>
        {
            badge.Property(entity => entity.Stamp).IsConcurrencyToken();
            badge.HasIndex(entity => entity.ExternalId).IsUnique();
            badge.Property(entity => entity.Label).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        });
    }
}

[GeneratedRepository(typeof(Badge), Version = nameof(Badge.Stamp))]
[AlternateKey(nameof(Badge.ExternalId))]
internal sealed partial class BadgeRepository(BadgeContext context) :
    IGetById<BadgeContract, int>,
    IGetPage<BadgeContract>,
    IAdd<BadgeContract, BadgeValues>,
    IUpdateById<BadgeContract, int, BadgeValues, int>,
    IUpsertByAlternateKey<BadgeContract, int, BadgeValues>,
    IDeleteById<BadgeContract, int>
{
    partial void ShapeQuery(ref IQueryable<Badge> query)
    {
        query = query.Where(badge => !badge.Hidden);
    }
}
