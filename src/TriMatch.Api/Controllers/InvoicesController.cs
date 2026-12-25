using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TriMatch.Api.Data;
using TriMatch.Api.Services;
using TriMatch.Domain;

namespace TriMatch.Api.Controllers;

[ApiController, Route("api/invoices")]
public class InvoicesController(AppDbContext db, InvoiceMatching matching) : ControllerBase
{
    private const int MaxUploadBytes = 5 * 1024 * 1024;

    [HttpGet]
    public Task<List<InvoiceSummary>> List(InvoiceStatus? status) =>
        db.Invoices
            .Where(i => status == null || i.Status == status)
            .OrderByDescending(i => i.Id)
            .Select(i => new InvoiceSummary(
                i.Id, i.Number, i.PurchaseOrder.Supplier.Name, i.PurchaseOrderId, i.PurchaseOrder.Number,
                i.Total, i.Status, i.CreatedAt))
            .ToListAsync();

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceDetail>> Get(int id)
    {
        var invoice = await LoadAsync(id);
        return invoice is null ? NotFound() : ToDetail(invoice);
    }

    [HttpPost, Authorize(Roles = Roles.Finance)]
    public async Task<ActionResult<InvoiceDetail>> Create(CreateInvoiceRequest request)
    {
        var supplierId = await SupplierOfOrderAsync(request.PurchaseOrderId);
        if (supplierId is null)
        {
            ModelState.AddModelError("purchaseOrderId", "Unknown purchase order.");
            return ValidationProblem(ModelState);
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockSupplierAsync(supplierId.Value);
        var order = await db.PurchaseOrders.WithDetails().SingleAsync(o => o.Id == request.PurchaseOrderId);

        var invoice = new Invoice
        {
            Number = request.Number.Trim(),
            PurchaseOrder = order,
            PurchaseOrderId = order.Id,
            Total = request.Total,
            CreatedAt = DateTimeOffset.UtcNow,
            Lines = request.Lines.Select((l, index) => new InvoiceLine
            {
                LineNo = index + 1,
                Sku = l.Sku.Trim(),
                Description = l.Description?.Trim() ?? "",
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                PurchaseOrderLineId = order.Lines
                    .SingleOrDefault(o => o.Product.Sku.Equals(l.Sku.Trim(), StringComparison.OrdinalIgnoreCase))?.Id
            }).ToList()
        };

        invoice.Discrepancies = await matching.MatchAsync(invoice, order);
        invoice.Status = invoice.Discrepancies.Count == 0 ? InvoiceStatus.Approved : InvoiceStatus.NeedsReview;
        AddHistory(invoice, "Submitted");
        if (invoice.Status == InvoiceStatus.Approved)
            AddHistory(invoice, "Approved", "All checks passed.");

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return CreatedAtAction(nameof(Get), new { id = invoice.Id }, ToDetail(invoice));
    }

    [HttpPost("{id:int}/approve"), Authorize(Roles = Roles.Finance)]
    public Task<ActionResult<InvoiceDetail>> Approve(int id, DecisionRequest request) =>
        DecideAsync(id, InvoiceStatus.ApprovedWithOverride, request.Comment);

    [HttpPost("{id:int}/reject"), Authorize(Roles = Roles.Finance)]
    public Task<ActionResult<InvoiceDetail>> Reject(int id, DecisionRequest request) =>
        DecideAsync(id, InvoiceStatus.Rejected, request.Comment);

    /// <summary>Returns a proposal for the invoice form. Nothing is saved.</summary>
    [HttpPost("extract"), Authorize(Roles = Roles.Finance)]
    public async Task<ActionResult<Extraction>> Extract(
        IFormFile file, [FromServices] InvoiceExtractor extractor, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".txt") || file.Length is 0 or > MaxUploadBytes)
        {
            ModelState.AddModelError("file", "Upload a PDF or .txt file of at most 5 MB.");
            return ValidationProblem(ModelState);
        }

        using var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);
        return await extractor.ExtractAsync(content.ToArray(), isPdf: extension == ".pdf", cancellationToken);
    }

    private async Task<ActionResult<InvoiceDetail>> DecideAsync(int id, InvoiceStatus decision, string comment)
    {
        var orderId = await db.Invoices.Where(i => i.Id == id)
            .Select(i => (int?)i.PurchaseOrderId).SingleOrDefaultAsync();
        if (orderId is null)
            return NotFound();

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockSupplierAsync((await SupplierOfOrderAsync(orderId.Value))!.Value);
        // Loaded after taking the lock, so this sees any decision made while we waited.
        var invoice = (await LoadAsync(id))!;

        if (invoice.Status != InvoiceStatus.NeedsReview)
            return Conflict($"The invoice is already {invoice.Status}.");

        if (decision == InvoiceStatus.ApprovedWithOverride)
        {
            // Another approval may have used up received quantity since Finance looked at this invoice.
            var order = await db.PurchaseOrders.WithDetails().SingleAsync(o => o.Id == invoice.PurchaseOrderId);
            var current = await matching.MatchAsync(invoice, order);
            var seen = invoice.Discrepancies.Select(Key).ToHashSet();
            if (current.Any(d => !seen.Contains(Key(d))))
            {
                invoice.Discrepancies = current;
                AddHistory(invoice, "Rematched", "The matching result changed before approval.");
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                return Conflict("The matching result has changed. Review the discrepancies and approve again.");
            }
        }

        invoice.Status = decision;
        AddHistory(invoice, decision.ToString(), comment.Trim());
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ToDetail(invoice);

        static (DiscrepancyCode, int?, decimal?, decimal?) Key(Discrepancy d) =>
            (d.Code, d.LineNo, d.Expected, d.Actual);
    }

    private ObjectResult Conflict(string detail) =>
        Problem(statusCode: StatusCodes.Status409Conflict, detail: detail);

    private Task<int?> SupplierOfOrderAsync(int orderId) =>
        db.PurchaseOrders.Where(o => o.Id == orderId).Select(o => (int?)o.SupplierId).SingleOrDefaultAsync();

    private Task<Invoice?> LoadAsync(int id) =>
        db.Invoices
            .Include(i => i.PurchaseOrder).ThenInclude(o => o.Supplier)
            .Include(i => i.Lines)
            .Include(i => i.Discrepancies)
            .Include(i => i.History)
            .AsSplitQuery()
            .SingleOrDefaultAsync(i => i.Id == id);

    private void AddHistory(Invoice invoice, string action, string? comment = null) =>
        invoice.History.Add(new HistoryEntry
        {
            At = DateTimeOffset.UtcNow, User = User.Identity!.Name!, Action = action, Comment = comment
        });

    private static InvoiceDetail ToDetail(Invoice i) => new(
        i.Id, i.Number, i.PurchaseOrder.Supplier.Name, i.PurchaseOrderId, i.PurchaseOrder.Number,
        i.Total, i.Status, i.CreatedAt,
        i.Lines.OrderBy(l => l.LineNo)
            .Select(l => new InvoiceLineDto(l.LineNo, l.Sku, l.Description, l.Quantity, l.UnitPrice)),
        i.Discrepancies.OrderBy(d => d.LineNo ?? int.MaxValue).ThenBy(d => d.Code)
            .Select(d => new DiscrepancyDto(d.Code, d.LineNo, d.Expected, d.Actual, d.Message)),
        i.History.OrderBy(h => h.Id).Select(h => new HistoryDto(h.At, h.User, h.Action, h.Comment)));
}
