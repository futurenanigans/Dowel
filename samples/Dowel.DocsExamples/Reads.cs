using Microsoft.EntityFrameworkCore;

namespace Dowel.DocsExamples.Reads
{
    internal sealed class CustomerEntity
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";
    }

    internal sealed class OrderLineEntity
    {
        public int Id { get; set; }

        public int OrderId { get; set; }

        public string Product { get; set; } = "";

        public int Quantity { get; set; }
    }

    internal sealed class OrderEntity
    {
        public int Id { get; set; }

        public string OrderNo { get; set; } = "";

        public decimal Total { get; set; }

        public int CustomerId { get; set; }

        public required CustomerEntity Customer { get; set; }

        public int? ReferrerId { get; set; }

        public CustomerEntity? Referrer { get; set; }

        public List<OrderLineEntity> Lines { get; set; } = [];
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    }
}

namespace Dowel.DocsExamples.Reads.Lookup
{
    internal sealed record Order(int Id, decimal Total);

    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) :
        IGetById<Order, int>,
        IGetByIds<Order, int>,
        IExistsById<Order, int>,
        IGetPage<Order>;

    internal static class Usage
    {
        public static async Task<(Order? Order, bool Exists, PagedResult<Order> Page)> RunAsync(ShopContext context, CancellationToken cancellationToken)
        {
            OrderRepository orders = new(context);
            Order? order = await ((IGetById<Order, int>)orders).GetAsync(42, cancellationToken);
            bool exists = await ((IExistsById<Order, int>)orders).ExistsAsync(42, cancellationToken);
            PagedResult<Order> page = await ((IGetPage<Order>)orders).ListAsync(page: 2, pageSize: 20, cancellationToken);
            return (order, exists, page);
        }

        public static Task<IReadOnlyList<Order>> SeveralAsync(ShopContext context, CancellationToken cancellationToken)
        {
            IGetByIds<Order, int> orders = new OrderRepository(context);
            return orders.GetAsync([7, 19, 1999], cancellationToken);
        }
    }
}

namespace Dowel.DocsExamples.ReadsByNamedKey
{
    internal sealed class OrderEntity
    {
        public string Number { get; set; } = "";

        public decimal Total { get; set; }
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OrderEntity>().HasKey(order => order.Number);
        }
    }

    internal sealed record Order(string Number, decimal Total);

    [GeneratedRepository(typeof(OrderEntity), Key = nameof(OrderEntity.Number))]
    internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, string>;
}

namespace Dowel.DocsExamples.Reads.Mapped
{
    internal sealed record Order(int Id, string Number, decimal Total);

    [MapColumn(nameof(Order.Number), nameof(OrderEntity.OrderNo))]
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>;
}

namespace Dowel.DocsExamples.Reads.Navigations
{
    internal sealed record Customer(int Id, string Name);

    internal sealed record OrderLine(string Product, int Quantity);

    internal sealed record Order(int Id, Customer Customer, Customer? Referrer, IReadOnlyList<OrderLine> Lines);

    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>;
}

namespace Dowel.DocsExamples.Reads.Path
{
    internal sealed record Order(int Id, string CustomerName);

    [MapColumn(nameof(Order.CustomerName), "Customer.Name")]
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>;
}
