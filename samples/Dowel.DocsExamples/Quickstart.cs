using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Dowel.DocsExamples.Quickstart;

// The quickstart in README.md. This project compiles the examples in the README and under docs/, one file for each
// page and one namespace for each example, so an API change that breaks an example fails the build. The examples are
// copied by hand, so a change to a docs example is made here too.
internal sealed class OrderEntity
{
    public int Id { get; set; }

    public string Reference { get; set; } = "";

    public decimal Total { get; set; }
}

internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();
}

internal sealed record Order(int Id, string Reference, decimal Total);

internal sealed record OrderValues(string Reference, decimal Total);

[GeneratedRepository(typeof(OrderEntity))]
internal sealed partial class OrderRepository(ShopContext context) :
    IGetById<Order, int>,
    IGetPage<Order>,
    IAdd<Order, OrderValues>,
    IDeleteById<Order, int>;

internal sealed class PlaceOrder(ShopContext context, IAdd<Order, OrderValues> orders)
{
    public async Task<Order> RunAsync(OrderValues values, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        Order added = await orders.AddAsync(values, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return added;
    }
}

internal static class Usage
{
    public static void Register(IServiceCollection services)
    {
        OrderRepository.Register(services);
    }

    public static async Task<(Order? Order, PagedResult<Order> Page)> ReadAsync(ShopContext context, int id, IPagedRequest request, CancellationToken cancellationToken)
    {
        OrderRepository orders = new(context);
        Order? order = await ((IGetById<Order, int>)orders).GetAsync(id, cancellationToken);
        PagedResult<Order> page = await ((IGetPage<Order>)orders).ListAsync(request.Page, request.PageSize, cancellationToken);
        return (order, page);
    }
}
