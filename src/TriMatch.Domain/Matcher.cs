using System.Globalization;

namespace TriMatch.Domain;

/// <summary>What the order and the warehouse say about one purchase order line.</summary>
/// <param name="Approved">Quantity already approved on other invoices.</param>
public record OrderedLine(string Sku, decimal UnitPrice, decimal Received, decimal Approved);

/// <summary>Three-way match of an invoice against its purchase order and goods receipts.</summary>
public static class Matcher
{
    public const decimal DefaultPriceTolerance = 0.01m;

    public static List<Discrepancy> Match(
        Invoice invoice,
        IEnumerable<OrderedLine> orderedLines,
        bool isDuplicate,
        decimal priceTolerance = DefaultPriceTolerance)
    {
        var result = new List<Discrepancy>();
        var ordered = orderedLines.ToDictionary(l => l.Sku, StringComparer.OrdinalIgnoreCase);
        // The same SKU may appear on several invoice lines, so track what is still billable.
        var available = ordered.ToDictionary(p => p.Key, p => p.Value.Received - p.Value.Approved,
            StringComparer.OrdinalIgnoreCase);

        foreach (var line in invoice.Lines.OrderBy(l => l.LineNo))
        {
            if (!ordered.TryGetValue(line.Sku, out var order))
            {
                Add(DiscrepancyCode.ProductNotOnOrder, line.LineNo, null, null,
                    $"Product {line.Sku} is not on the purchase order.");
                continue;
            }

            var billable = Math.Max(available[line.Sku], 0);
            if (line.Quantity > billable)
                Add(DiscrepancyCode.QuantityOverReceived, line.LineNo, billable, line.Quantity,
                    string.Create(CultureInfo.InvariantCulture,
                        $"Invoiced {line.Quantity:0.####} of {line.Sku}, only {billable:0.####} received and not yet approved."));
            available[line.Sku] -= line.Quantity;

            if (Math.Abs(line.UnitPrice - order.UnitPrice) > order.UnitPrice * priceTolerance)
                Add(DiscrepancyCode.PriceMismatch, line.LineNo, order.UnitPrice, line.UnitPrice,
                    string.Create(CultureInfo.InvariantCulture,
                        $"Unit price {line.UnitPrice:0.00##} differs from the ordered price {order.UnitPrice:0.00##}."));
        }

        var sum = Math.Round(invoice.Lines.Sum(l => l.Quantity * l.UnitPrice), 2, MidpointRounding.AwayFromZero);
        if (Math.Abs(invoice.Total - sum) > 0.01m)
            Add(DiscrepancyCode.TotalMismatch, null, sum, invoice.Total,
                string.Create(CultureInfo.InvariantCulture,
                    $"Stated total {invoice.Total:0.00} differs from the sum of lines {sum:0.00}."));

        if (isDuplicate)
            Add(DiscrepancyCode.DuplicateInvoiceNumber, null, null, null,
                $"Invoice number {invoice.Number} already exists for this supplier.");

        return result;

        void Add(DiscrepancyCode code, int? lineNo, decimal? expected, decimal? actual, string message) =>
            result.Add(new Discrepancy
            {
                Code = code, LineNo = lineNo, Expected = expected, Actual = actual, Message = message
            });
    }
}
