using Microsoft.EntityFrameworkCore;

namespace Dowel.DocsExamples.Model;

internal sealed class OrderEntity
{
    public string Number { get; set; } = "";

    public string? ExternalId { get; set; }

    public decimal Total { get; set; }

    public DateTime CreatedAt { get; set; }

    public byte[] Stamp { get; set; } = [];
}

internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderEntity>(order =>
        {
            order.HasKey(entity => entity.Number);
            order.HasIndex(entity => entity.ExternalId).IsUnique();
            order.Property(entity => entity.Stamp).IsRowVersion();
        });
    }
}

internal sealed record Order(string Number, decimal Total, byte[] Stamp);

internal sealed record OrderValues(decimal Total);

internal interface IOrderRepository :
    IGetById<Order, string>,
    IUpdateById<Order, string, OrderValues, byte[]>,
    IDeleteByAlternateKey<Order, string>;

[AlternateKey(nameof(OrderEntity.ExternalId))]
[NotWritten(nameof(OrderEntity.CreatedAt))]
[GeneratedRepository(typeof(OrderEntity), Key = nameof(OrderEntity.Number), Version = nameof(OrderEntity.Stamp))]
internal sealed partial class OrderRepository(ShopContext context) : IOrderRepository;

internal static class ModelCheck
{
    public static void OrderRepositoryMatchesTheModel(DbContextOptions<ShopContext> options)
    {
        using ShopContext context = new(options);
        OrderRepository.VerifyModel(context.Model);
    }
}
