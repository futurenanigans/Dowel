using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace Dowel.Tests;

// Runs a projection that reads through navigations on SQLite in memory: a nested contract from a required and from an
// optional navigation, a list from a collection navigation, a dotted [MapColumn] path, and an insert that reads its
// row back to fill them.
public class GeneratedNavigationTests : IDisposable
{
    private const int ReferredPurchase = 1;
    private const int DirectPurchase = 2;

    private static readonly BuyerContract s_ada = new(1, "Ada");
    private static readonly BuyerContract s_bo = new(2, "Bo");

    private readonly TestDatabase _database = TestDatabase.Open();

    public GeneratedNavigationTests()
    {
        using ShopContext context = NewContext();
        context.Database.EnsureCreated();
        Buyer ada = new() { Id = s_ada.Id, Name = s_ada.Name };
        Buyer bo = new() { Id = s_bo.Id, Name = s_bo.Name };
        context.Add(new Purchase
        {
            Buyer = ada,
            Referrer = bo,
            Lines = [new() { Product = "Nail", Quantity = 3 }, new() { Product = "Screw", Quantity = 5 }],
        });
        context.SaveChanges();
        context.Add(new Purchase { Buyer = bo });
        context.SaveChanges();
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task GetByIdReadsNestedContractsCollectionsAndPathsThroughTheNavigations()
    {
        await using ShopContext context = NewContext();
        IGetById<PurchaseContract, int> purchases = new PurchaseRepository(context);

        PurchaseContract? referred = await purchases.GetAsync(ReferredPurchase, Cancellation);
        PurchaseContract? direct = await purchases.GetAsync(DirectPurchase, Cancellation);

        Assert.NotNull(referred);
        Assert.Equal(s_ada, referred.Buyer);
        Assert.Equal(s_ada.Name, referred.BuyerName);
        Assert.Equal(s_bo, referred.Referrer);
        Assert.Equal([new LineContract("Nail", 3), new LineContract("Screw", 5)], referred.Lines.OrderBy(line => line.Product));
        Assert.NotNull(direct);
        Assert.Null(direct.Referrer);
        Assert.Empty(direct.Lines);
    }

    [Fact]
    public async Task PageReadsTheSameNavigationsForEveryRow()
    {
        await using ShopContext context = NewContext();
        IGetPage<PurchaseContract> purchases = new PurchaseRepository(context);

        PagedResult<PurchaseContract> page = await purchases.ListAsync(1, 10, Cancellation);

        Assert.Equal([ReferredPurchase, DirectPurchase], page.Items.Select(purchase => purchase.Id));
        Assert.Equal([s_ada, s_bo], page.Items.Select(purchase => purchase.Buyer));
        Assert.Equal([s_ada.Name, s_bo.Name], page.Items.Select(purchase => purchase.BuyerName));
        Assert.Equal([s_bo, null], page.Items.Select(purchase => purchase.Referrer));
        Assert.Equal([2, 0], page.Items.Select(purchase => purchase.Lines.Count));
    }

    [Fact]
    public async Task AddReadsTheSavedRowBackWithTheNavigationsItsForeignKeysName()
    {
        await using ShopContext context = NewContext();
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(Cancellation);
        IAdd<PurchaseContract, PurchaseValues> purchases = new PurchaseRepository(context);

        PurchaseContract added = await purchases.AddAsync(new PurchaseValues(BuyerId: s_ada.Id, ReferrerId: s_bo.Id), Cancellation);

        Assert.True(added.Id > DirectPurchase);
        Assert.Equal(s_ada, added.Buyer);
        Assert.Equal(s_ada.Name, added.BuyerName);
        Assert.Equal(s_bo, added.Referrer);
        Assert.Empty(added.Lines);
    }

    private ShopContext NewContext()
    {
        return new ShopContext(_database.Builder<ShopContext>().Options);
    }
}

internal sealed class Buyer
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

internal sealed class Purchase
{
    public int Id { get; set; }

    public int BuyerId { get; set; }

    public Buyer Buyer { get; set; } = null!;

    public int? ReferrerId { get; set; }

    public Buyer? Referrer { get; set; }

    public List<PurchaseLine> Lines { get; set; } = [];
}

internal sealed class PurchaseLine
{
    public int Id { get; set; }

    public int PurchaseId { get; set; }

    public string Product { get; set; } = string.Empty;

    public int Quantity { get; set; }
}

internal sealed record PurchaseContract(int Id, BuyerContract Buyer, string BuyerName, IReadOnlyList<LineContract> Lines)
{
    public BuyerContract? Referrer { get; init; }
}

internal sealed record BuyerContract(int Id, string Name);

internal sealed record LineContract(string Product, int Quantity);

internal sealed record PurchaseValues(int BuyerId, int? ReferrerId);

internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<Purchase> Purchases => Set<Purchase>();
}

[GeneratedRepository(typeof(Purchase))]
[MapColumn(nameof(PurchaseContract.BuyerName), "Buyer.Name")]
internal sealed partial class PurchaseRepository(ShopContext context) :
    IGetById<PurchaseContract, int>,
    IGetPage<PurchaseContract>,
    IAdd<PurchaseContract, PurchaseValues>;
