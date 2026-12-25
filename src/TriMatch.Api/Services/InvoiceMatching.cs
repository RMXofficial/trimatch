using Microsoft.EntityFrameworkCore;
using TriMatch.Api.Data;
using TriMatch.Domain;

namespace TriMatch.Api.Services;

/// <summary>Loads what the matching engine needs from the database and runs it.</summary>
public class InvoiceMatching(AppDbContext db, IConfiguration configuration)
{
    private readonly decimal _priceTolerance =
        configuration.GetValue("Matching:PriceTolerance", Matcher.DefaultPriceTolerance);

    /// <summary>Call inside a transaction, after <see cref="AppDbContext.LockSupplierAsync"/>.</summary>
    public async Task<List<Discrepancy>> MatchAsync(Invoice invoice, PurchaseOrder order)
    {
        var approved = await db.ApprovedQuantitiesAsync(order.Id, exceptInvoiceId: invoice.Id);
        var orderedLines = order.Lines.Select(l => new OrderedLine(
            l.Product.Sku, l.UnitPrice, l.Received, approved.GetValueOrDefault(l.Id)));

        // A new invoice (Id 0) is compared with every other one. An existing invoice is only a duplicate
        // of an earlier one, or of one that has been approved since.
        var isDuplicate = await db.Invoices.AnyAsync(i =>
            i.PurchaseOrder.SupplierId == order.SupplierId && i.Number == invoice.Number &&
            i.Id != invoice.Id && i.Status != InvoiceStatus.Rejected &&
            (invoice.Id == 0 || i.Id < invoice.Id || i.Status != InvoiceStatus.NeedsReview));

        return Matcher.Match(invoice, orderedLines, isDuplicate, _priceTolerance);
    }
}
