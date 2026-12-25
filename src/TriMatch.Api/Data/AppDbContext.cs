using Microsoft.EntityFrameworkCore;
using TriMatch.Domain;

namespace TriMatch.Api.Data;

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string Role { get; set; }
    public string PasswordHash { get; set; } = "";
}

public static class Roles
{
    public const string Purchasing = "Purchasing";
    public const string Warehouse = "Warehouse";
    public const string Finance = "Finance";
}

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Discrepancy> Discrepancies => Set<Discrepancy>();
    public DbSet<HistoryEntry> HistoryEntries => Set<HistoryEntry>();

    /// <summary>
    /// Holds an update lock on the supplier row until the current transaction ends. Everything that
    /// changes received or approved quantities takes it first, so those writes happen one at a time.
    /// </summary>
    public Task LockSupplierAsync(int supplierId) =>
        Database.ExecuteSqlAsync($"SELECT Id FROM Suppliers WITH (UPDLOCK) WHERE Id = {supplierId}");

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<decimal>().HavePrecision(18, 4);
        builder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        builder.Properties<string>().HaveMaxLength(500);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(u => u.Email).IsUnique();
        model.Entity<Product>().HasIndex(p => p.Sku).IsUnique();

        model.HasSequence<int>("PurchaseOrderNumbers").StartsAt(1001);
        model.Entity<PurchaseOrder>(order =>
        {
            order.Property(o => o.Number).HasDefaultValueSql("CONCAT('PO-', NEXT VALUE FOR PurchaseOrderNumbers)");
            order.HasIndex(o => o.Number).IsUnique();
        });

        model.Entity<Invoice>().HasIndex(i => i.Number);
        model.Entity<Invoice>().HasIndex(i => i.Status);
        // No cascade: an invoice line must not disappear because an order line was deleted.
        model.Entity<InvoiceLine>().HasOne<PurchaseOrderLine>().WithMany()
            .HasForeignKey(l => l.PurchaseOrderLineId).OnDelete(DeleteBehavior.NoAction);
    }
}
