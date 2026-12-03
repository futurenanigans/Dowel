using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Dowel.DocsExamples.Writes.Add
{
    internal sealed class OrderEntity
    {
        public int Id { get; set; }

        public string OrderNo { get; set; } = "";

        public decimal Total { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    }

    internal sealed record Order(int Id, string Number, decimal Total);

    internal sealed record OrderValues(string Number, decimal Total);

    [MapColumn(nameof(OrderValues.Number), nameof(OrderEntity.OrderNo))]
    [NotWritten(nameof(OrderEntity.CreatedAt))]
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IAdd<Order, OrderValues>;

    internal static class Usage
    {
        public static async Task<Order> RunAsync(ShopContext context, CancellationToken cancellationToken)
        {
            IAdd<Order, OrderValues> orders = new OrderRepository(context);
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            Order added = await orders.AddAsync(new OrderValues("A-1001", 250m), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return added;
        }

        public static Task<Order> RunWithRetriesAsync(ShopContext context, CancellationToken cancellationToken)
        {
            IAdd<Order, OrderValues> orders = new OrderRepository(context);
            IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();
            return strategy.ExecuteAsync(
                async attempt =>
                {
                    context.ChangeTracker.Clear();
                    await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(attempt);
                    Order added = await orders.AddAsync(new OrderValues("A-1003", 275m), attempt);
                    await context.SaveChangesAsync(attempt);
                    await transaction.CommitAsync(attempt);
                    return added;
                },
                cancellationToken);
        }
    }
}

namespace Dowel.DocsExamples.Writes.Update
{
    internal sealed class OrderEntity
    {
        public int Id { get; set; }

        public string Reference { get; set; } = "";

        public string? Note { get; set; }

        public decimal Total { get; set; }

        [Timestamp]
        public byte[] Version { get; set; } = [];
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    }

    internal sealed record Order(int Id, string Reference, byte[] Version);

    internal sealed record OrderValues(string Reference, decimal Total);

    internal sealed class OrderPatch
    {
        public Optional<string> Reference { get; init; }

        public Optional<string?> Note { get; init; }
    }

    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) :
        IGetById<Order, int>,
        IUpdateById<Order, int, OrderValues, byte[]>,
        IUpdateById<Order, int, OrderPatch, byte[]>,
        IDeleteById<Order, int>;

    internal static class Usage
    {
        public static async Task<bool> UpdateAsync(ShopContext context, Order order, CancellationToken cancellationToken)
        {
            IUpdateById<Order, int, OrderValues, byte[]> orders = new OrderRepository(context);
            bool found = await orders.UpdateAsync(order.Id, new OrderValues("A-1002", 300m), order.Version, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return found;
        }

        public static async Task<bool> PatchAsync(ShopContext context, int id, byte[] version, CancellationToken cancellationToken)
        {
            IUpdateById<Order, int, OrderPatch, byte[]> updates = new OrderRepository(context);
            bool found = await updates.UpdateAsync(id, new OrderPatch { Note = null }, version, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return found;
        }

        public static async Task<bool> DeleteAsync(ShopContext context, int id, CancellationToken cancellationToken)
        {
            IDeleteById<Order, int> orders = new OrderRepository(context);
            bool existed = await orders.DeleteAsync(id, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return existed;
        }
    }
}

namespace Dowel.DocsExamples.Writes.Sync
{
    internal sealed class OrderEntity
    {
        public int Id { get; set; }

        public string? ExternalId { get; set; }

        public string Reference { get; set; } = "";

        public decimal Total { get; set; }
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OrderEntity>().HasIndex(order => order.ExternalId).IsUnique();
        }
    }

    internal sealed record Order(int Id, string Reference, decimal Total);

    internal sealed record OrderValues(string Reference, decimal Total);

    [AlternateKey(nameof(OrderEntity.ExternalId))]
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) :
        IAdd<Order, OrderValues>,
        IGetByAlternateKey<Order, string>,
        IUpsertByAlternateKey<Order, string, OrderValues>,
        IDeleteByAlternateKey<Order, string>;

    internal static class Usage
    {
        public static Task<Order?> FindAsync(ShopContext context, CancellationToken cancellationToken)
        {
            IGetByAlternateKey<Order, string> orders = new OrderRepository(context);
            return orders.GetAsync("crm-8050", cancellationToken);
        }


        public static async Task<bool> SyncAsync(ShopContext context, OrderValues values, CancellationToken cancellationToken)
        {
            OrderRepository orders = new(context);
            await ((IUpsertByAlternateKey<Order, string, OrderValues>)orders).UpsertAsync("crm-7731", values, cancellationToken);
            bool existed = await ((IDeleteByAlternateKey<Order, string>)orders).DeleteAsync("crm-9001", cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return existed;
        }

        public static async Task<Order> StagedThenAddedAsync(ShopContext context, string externalId, OrderValues values, OrderValues other, CancellationToken cancellationToken)
        {
            OrderRepository orders = new(context);
            IUpsertByAlternateKey<Order, string, OrderValues> upserts = orders;
            IAdd<Order, OrderValues> adds = orders;
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);

            await upserts.UpsertAsync(externalId, values, cancellationToken);
            Order added = await adds.AddAsync(other, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return added;
        }
    }
}
