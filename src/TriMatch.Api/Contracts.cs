using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using TriMatch.Domain;

namespace TriMatch.Api;

// Request and response bodies of the API.

public record LoginRequest([Required] string Email, [Required] string Password);
public record LoginResponse(string Token, string Email, string Role);

public record SupplierDto(int Id, string Name);
public record ProductDto(int Id, string Sku, string Name);

public record CreateOrderRequest(int SupplierId, [Required, MinLength(1)] List<CreateOrderLine> Lines);
public record CreateOrderLine(
    int ProductId,
    [Range(0.001, 1_000_000)] decimal Quantity,
    [Range(0.01, 1_000_000)] decimal UnitPrice);

public record ReceiptRequest([Required, MinLength(1)] List<ReceiptLine> Lines);
public record ReceiptLine(int LineNo, [Range(0.001, 1_000_000)] decimal Quantity);

public record OrderSummary(
    int Id, string Number, int SupplierId, string SupplierName, DateTimeOffset CreatedAt,
    decimal Total, PurchaseOrderStatus Status);

public record OrderDetail(
    int Id, string Number, int SupplierId, string SupplierName, DateTimeOffset CreatedAt,
    decimal Total, PurchaseOrderStatus Status, IEnumerable<OrderLineDto> Lines)
    : OrderSummary(Id, Number, SupplierId, SupplierName, CreatedAt, Total, Status);

public record OrderLineDto(
    int LineNo, int ProductId, string Sku, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal Received, decimal Invoiced);

public record CreateInvoiceRequest(
    int PurchaseOrderId,
    [Required, StringLength(50)] string Number,
    [Range(0, 1_000_000_000)] decimal Total,
    [Required, MinLength(1), MaxLength(200)] List<CreateInvoiceLine> Lines);

public record CreateInvoiceLine(
    [Required, StringLength(50)] string Sku,
    [StringLength(500)] string? Description,
    [Range(0.001, 1_000_000)] decimal Quantity,
    [Range(0, 1_000_000)] decimal UnitPrice);

public record DecisionRequest([Required, StringLength(500)] string Comment);

public record InvoiceSummary(
    int Id, string Number, string SupplierName, int PurchaseOrderId, string PurchaseOrderNumber,
    decimal Total, InvoiceStatus Status, DateTimeOffset CreatedAt);

public record InvoiceDetail(
    int Id, string Number, string SupplierName, int PurchaseOrderId, string PurchaseOrderNumber,
    decimal Total, InvoiceStatus Status, DateTimeOffset CreatedAt,
    IEnumerable<InvoiceLineDto> Lines,
    IEnumerable<DiscrepancyDto> Discrepancies,
    IEnumerable<HistoryDto> History)
    : InvoiceSummary(Id, Number, SupplierName, PurchaseOrderId, PurchaseOrderNumber, Total, Status, CreatedAt);

public record InvoiceLineDto(int LineNo, string Sku, string Description, decimal Quantity, decimal UnitPrice);
public record DiscrepancyDto(DiscrepancyCode Code, int? LineNo, decimal? Expected, decimal? Actual, string Message);
public record HistoryDto(DateTimeOffset At, string User, string Action, string? Comment);

public record OpenLiability(
    int SupplierId, string SupplierName,
    [property: Precision(18, 2)] decimal ApprovedUnpaid,
    [property: Precision(18, 2)] decimal NeedsReview,
    [property: Precision(18, 2)] decimal ReceivedNotInvoiced);
