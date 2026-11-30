using Microsoft.EntityFrameworkCore;

namespace Dowel.DocsExamples.Filters
{
    internal enum OrderStatus
    {
        Open,
        Shipped,
    }

    internal enum OrderColumn
    {
        PlacedAt,
        Total,
        CustomerName,
    }

    internal sealed class CustomerEntity
    {
        public int Id { get; set; }

        public string Name { get; set; } = "";
    }

    internal sealed class OrderEntity
    {
        public int Id { get; set; }

        public OrderStatus Status { get; set; }

        public string? Note { get; set; }

        public decimal Total { get; set; }

        public DateTime PlacedAt { get; set; }

        public int CustomerId { get; set; }

        public required CustomerEntity Customer { get; set; }
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    }

    internal sealed record Order(int Id, DateTime PlacedAt, decimal Total, string CustomerName);

    internal sealed record OrderFilter(int Page, int PageSize) : IPagedRequest
    {
        public Optional<OrderStatus> Status { get; init; }

        public Optional<string?> Note { get; init; }

        public Optional<IReadOnlyList<int>> Id { get; init; }

        public Optional<ValueRange<decimal>> Total { get; init; }

        public Optional<string> CustomerName { get; init; }

        public Optional<SortOrder<OrderColumn>> Sort { get; init; }
    }
}

namespace Dowel.DocsExamples.Filters.Page
{
    [MapColumn(nameof(Order.CustomerName), "Customer.Name")]
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) :
        IGetFilteredPage<Order, OrderFilter>,
        ICountFiltered<Order, OrderFilter>;

    internal static class Usage
    {
        public static Task<PagedResult<Order>> RunAsync(ShopContext context, IPagedRequest request, CancellationToken cancellationToken)
        {
            IGetFilteredPage<Order, OrderFilter> orders = new OrderRepository(context);
            return orders.ListAsync(
                new OrderFilter(request.Page, request.PageSize)
                {
                    Status = OrderStatus.Open,
                    Total = new ValueRange<decimal>(100m, null),
                    Sort = new SortOrder<OrderColumn>(OrderColumn.PlacedAt, SortDirection.Descending),
                },
                cancellationToken);
        }
    }
}

namespace Dowel.DocsExamples.Filters.Search
{
    [MapColumn(nameof(Order.CustomerName), "Customer.Name")]
    [GenerateFilter(typeof(OrderFilter))]
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>
    {
        public Task<PagedResult<Order>> SearchAsync(OrderFilter filter, string? text, CancellationToken cancellationToken)
        {
            IQueryable<OrderEntity> rows = ApplyFilter(Rows(), filter);
            if (text is not null)
            {
                rows = rows.Where(entity => entity.Note != null && entity.Note.Contains(text));
            }

            return ToPageAsync(ApplySort(rows, filter).Select(Projection), filter.Page, filter.PageSize, cancellationToken);
        }
    }
}
