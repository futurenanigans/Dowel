using Dowel.DocsExamples.StampedOnSave;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

[assembly: Dowel.SetOnSave(typeof(IAuditable))]

namespace Dowel.DocsExamples.StampedOnSave;

internal interface IAuditable
{
    DateTime CreatedAt { get; set; }
}

internal sealed class InvoiceEntity : IAuditable
{
    public int Id { get; set; }

    public string Number { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}

internal sealed class BillingContext(DbContextOptions<BillingContext> options) : DbContext(options)
{
    public DbSet<InvoiceEntity> Invoices => Set<InvoiceEntity>();

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (EntityEntry<IAuditable> entry in ChangeTracker.Entries<IAuditable>().Where(entry => entry.State == EntityState.Added))
        {
            entry.Entity.CreatedAt = DateTime.UtcNow;
        }

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}

internal sealed record Invoice(int Id, string Number);

internal sealed record InvoiceValues(string Number);

[GeneratedRepository(typeof(InvoiceEntity))]
internal sealed partial class InvoiceRepository(BillingContext context) : IAdd<Invoice, InvoiceValues>;
