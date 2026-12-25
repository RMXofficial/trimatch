using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TriMatch.Api.Data;
using TriMatch.Api.Services;
using TriMatch.Domain;

namespace TriMatch.Api.Controllers;

[ApiController, Route("api/purchase-orders")]
public class PurchaseOrdersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<OrderSummary>> List()
    {
        var orders = await db.PurchaseOrders.WithDetails().OrderByDescending(o => o.Id).ToListAsync();
        return orders.Select(o => new OrderSummary(
            o.Id, o.Number, o.SupplierId, o.Supplier.Name, o.CreatedAt, o.Total, o.Status));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDetail>> Get(int id)
    {
        var order = await db.PurchaseOrders.WithDetails().SingleOrDefaultAsync(o => o.Id == id);
        return order is null ? NotFound() : await ToDetailAsync(order);
    }

    [HttpPost, Authorize(Roles = Roles.Purchasing)]
    public async Task<ActionResult<OrderDetail>> Create(CreateOrderRequest request)
    {
        var productIds = request.Lines.Select(l => l.ProductId).ToList();
        if (productIds.Distinct().Count() != productIds.Count)
            return Invalid("lines", "Each product can appear only once on an order.");
        if (!await db.Suppliers.AnyAsync(s => s.Id == request.SupplierId))
            return Invalid("supplierId", "Unknown supplier.");
        if (await db.Products.CountAsync(p => productIds.Contains(p.Id)) != productIds.Count)
            return Invalid("lines", "Unknown product.");

        var order = new PurchaseOrder
        {
            SupplierId = request.SupplierId,
            CreatedAt = DateTimeOffset.UtcNow,
            Lines = request.Lines.Select((l, index) => new PurchaseOrderLine
            {
                LineNo = index + 1, ProductId = l.ProductId, Quantity = l.Quantity, UnitPrice = l.UnitPrice
            }).ToList()
        };
        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        order = await db.PurchaseOrders.WithDetails().SingleAsync(o => o.Id == order.Id);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, await ToDetailAsync(order));
    }

    [HttpPost("{id:int}/receipts"), Authorize(Roles = Roles.Warehouse)]
    public async Task<ActionResult<OrderDetail>> Receive(int id, ReceiptRequest request)
    {
        var supplierId = await db.PurchaseOrders.Where(o => o.Id == id)
            .Select(o => (int?)o.SupplierId).SingleOrDefaultAsync();
        if (supplierId is null)
            return NotFound();

        // Without the lock, two receipts could both pass the "not more than ordered" check.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockSupplierAsync(supplierId.Value);
        var order = await db.PurchaseOrders.WithDetails().SingleAsync(o => o.Id == id);

        foreach (var group in request.Lines.GroupBy(l => l.LineNo))
        {
            var line = order.Lines.SingleOrDefault(l => l.LineNo == group.Key);
            if (line is null)
                return Invalid("lines", $"The order has no line {group.Key}.");

            var quantity = group.Sum(l => l.Quantity);
            if (line.Received + quantity > line.Quantity)
                return Invalid("lines", $"Line {line.LineNo}: cannot receive more than was ordered.");

            line.Receipts.Add(new GoodsReceipt
            {
                Quantity = quantity, ReceivedAt = DateTimeOffset.UtcNow, ReceivedBy = User.Identity!.Name!
            });
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return await ToDetailAsync(order);
    }

    private ActionResult Invalid(string field, string message)
    {
        ModelState.AddModelError(field, message);
        return ValidationProblem(ModelState);
    }

    private async Task<OrderDetail> ToDetailAsync(PurchaseOrder order)
    {
        var approved = await db.ApprovedQuantitiesAsync(order.Id);
        return new OrderDetail(
            order.Id, order.Number, order.SupplierId, order.Supplier.Name, order.CreatedAt, order.Total,
            order.Status,
            order.Lines.OrderBy(l => l.LineNo).Select(l => new OrderLineDto(
                l.LineNo, l.ProductId, l.Product.Sku, l.Product.Name,
                l.Quantity, l.UnitPrice, l.Received, approved.GetValueOrDefault(l.Id))));
    }
}
