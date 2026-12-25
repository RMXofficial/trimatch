using Microsoft.EntityFrameworkCore;
using TriMatch.Api.Data;
using TriMatch.Domain;

namespace TriMatch.Api.Services;

/// <summary>Queries shared by the order and invoice endpoints.</summary>
public static class Orders
{
    public static IQueryable<PurchaseOrder> WithDetails(this IQueryable<PurchaseOrder> orders) => orders
        .Include(o => o.Supplier)
        .Include(o => o.Lines).ThenInclude(l => l.Product)
        .Include(o => o.Lines).ThenInclude(l => l.Receipts)
        .AsSplitQuery();

    /// <summary>Approved quantity per order line, optionally leaving one invoice out.</summary>
    public static Task<Dictionary<int, decimal>> ApprovedQuantitiesAsync(
        this AppDbContext db, int orderId, int exceptInvoiceId = 0) =>
        db.Invoices
            .Where(i => i.PurchaseOrderId == orderId && i.Id != exceptInvoiceId &&
                        (i.Status == InvoiceStatus.Approved || i.Status == InvoiceStatus.ApprovedWithOverride))
            .SelectMany(i => i.Lines)
            .Where(l => l.PurchaseOrderLineId != null)
            .GroupBy(l => l.PurchaseOrderLineId!.Value)
            .ToDictionaryAsync(g => g.Key, g => g.Sum(l => l.Quantity));
}
