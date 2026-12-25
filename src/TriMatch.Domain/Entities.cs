namespace TriMatch.Domain;

public class Supplier
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class Product
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
}

public enum PurchaseOrderStatus { Open, PartiallyReceived, Received }

public class PurchaseOrder
{
    public int Id { get; set; }
    /// <summary>Assigned by the database (PO-1001, PO-1002, ...).</summary>
    public string Number { get; set; } = null!;
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public List<PurchaseOrderLine> Lines { get; set; } = [];

    public decimal Total => Lines.Sum(l => l.Quantity * l.UnitPrice);

    public PurchaseOrderStatus Status =>
        Lines.All(l => l.Received == 0) ? PurchaseOrderStatus.Open
        : Lines.All(l => l.Received >= l.Quantity) ? PurchaseOrderStatus.Received
        : PurchaseOrderStatus.PartiallyReceived;
}

public class PurchaseOrderLine
{
    public int Id { get; set; }
    public int PurchaseOrderId { get; set; }
    public int LineNo { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public List<GoodsReceipt> Receipts { get; set; } = [];

    public decimal Received => Receipts.Sum(r => r.Quantity);
}

public class GoodsReceipt
{
    public int Id { get; set; }
    public int PurchaseOrderLineId { get; set; }
    public decimal Quantity { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public required string ReceivedBy { get; set; }
}

public enum InvoiceStatus { NeedsReview, Approved, ApprovedWithOverride, Rejected }

public class Invoice
{
    public int Id { get; set; }
    public required string Number { get; set; }
    public int PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public decimal Total { get; set; }
    public InvoiceStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<InvoiceLine> Lines { get; set; } = [];
    public List<Discrepancy> Discrepancies { get; set; } = [];
    public List<HistoryEntry> History { get; set; } = [];
}

public class InvoiceLine
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public int LineNo { get; set; }
    public required string Sku { get; set; }
    public string Description { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>Null when the product is not on the purchase order.</summary>
    public int? PurchaseOrderLineId { get; set; }
}

public enum DiscrepancyCode
{
    ProductNotOnOrder,
    QuantityOverReceived,
    PriceMismatch,
    TotalMismatch,
    DuplicateInvoiceNumber
}

public class Discrepancy
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public DiscrepancyCode Code { get; set; }
    public int? LineNo { get; set; }
    public decimal? Expected { get; set; }
    public decimal? Actual { get; set; }
    public required string Message { get; set; }
}

public class HistoryEntry
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public DateTimeOffset At { get; set; }
    public required string User { get; set; }
    public required string Action { get; set; }
    public string? Comment { get; set; }
}
