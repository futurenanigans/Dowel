using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dowel.DocsExamples.CustomQueries
{
    internal sealed class OrderEntity
    {
        public int Id { get; set; }

        public string OrderNo { get; set; } = "";

        public int TenantId { get; set; }

        public bool Archived { get; set; }
    }

    internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
    {
        public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    }

    internal sealed record Order(int Id, string OrderNo);

    internal interface ITenant
    {
        int Id { get; }
    }
}

namespace Dowel.DocsExamples.CustomQueries.Search
{
    internal sealed record OrderQuery(string? Search, int Page, int PageSize) : IPagedRequest;

    internal interface IOrderRepository : IGetById<Order, int>
    {
        Task<Order?> GetByNumberAsync(string number, CancellationToken cancellationToken);

        Task<PagedResult<Order>> ListAsync(OrderQuery query, CancellationToken cancellationToken);
    }

    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IOrderRepository
    {
        public Task<Order?> GetByNumberAsync(string number, CancellationToken cancellationToken)
        {
            return Rows()
                .Where(entity => entity.OrderNo == number)
                .Select(Projection)
                .FirstOrDefaultAsync(cancellationToken);
        }

        public Task<PagedResult<Order>> ListAsync(OrderQuery query, CancellationToken cancellationToken)
        {
            IQueryable<OrderEntity> rows = Rows().AsNoTracking();
            if (query.Search is { } search)
            {
                rows = rows.Where(entity => entity.OrderNo.Contains(search));
            }

            return ToPageAsync(rows.OrderBy(entity => entity.Id).Select(Projection), query.Page, query.PageSize, cancellationToken);
        }

        public Task<Order?> GetThroughTheInterfaceAsync(int id, CancellationToken cancellationToken)
        {
            return ((IGetById<Order, int>)this).GetAsync(id, cancellationToken);
        }
    }

    internal static class Usage
    {
        public static void Register(IServiceCollection services)
        {
            OrderRepository.Register(services);
        }
    }
}

namespace Dowel.DocsExamples.CustomQueries.Replaced
{
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context) : IGetById<Order, int>, IDeleteById<Order, int>
    {
        async Task<bool> IDeleteById<Order, int>.DeleteAsync(int id, CancellationToken cancellationToken)
        {
            OrderEntity? existing = await Rows().FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);
            if (existing is null)
            {
                return false;
            }

            existing.Archived = true;
            return true;
        }
    }
}

namespace Dowel.DocsExamples.CustomQueries.Shaped
{
    [GeneratedRepository(typeof(OrderEntity))]
    internal sealed partial class OrderRepository(ShopContext context, ITenant tenant) : IGetById<Order, int>, IDeleteById<Order, int>
    {
        partial void ShapeQuery(ref IQueryable<OrderEntity> query)
        {
            query = query.Where(entity => entity.TenantId == tenant.Id && !entity.Archived);
        }
    }
}
