using TriMatch.Domain;

namespace TriMatch.Tests;

public class MatcherTests
{
    // Ordered at 10.00, 8 received, nothing approved yet.
    private static readonly OrderedLine Widget = new("WID", UnitPrice: 10m, Received: 8, Approved: 0);

    private static Invoice InvoiceFor(decimal total, params (string Sku, decimal Quantity, decimal Price)[] lines) => new()
    {
        Number = "INV-1",
        Total = total,
        Lines = lines.Select((l, i) => new InvoiceLine
        {
            LineNo = i + 1, Sku = l.Sku, Quantity = l.Quantity, UnitPrice = l.Price
        }).ToList()
    };

    [Fact]
    public void Matching_invoice_has_no_discrepancies()
    {
        var result = Matcher.Match(InvoiceFor(80m, ("WID", 8, 10m)), [Widget], isDuplicate: false);

        Assert.Empty(result);
    }

    [Fact]
    public void Sku_comparison_ignores_case()
    {
        Assert.Empty(Matcher.Match(InvoiceFor(10m, ("wid", 1, 10m)), [Widget], isDuplicate: false));
    }

    [Fact]
    public void Product_not_on_order()
    {
        var result = Matcher.Match(InvoiceFor(5m, ("OTHER", 1, 5m)), [Widget], isDuplicate: false);

        var discrepancy = Assert.Single(result);
        Assert.Equal(DiscrepancyCode.ProductNotOnOrder, discrepancy.Code);
        Assert.Equal(1, discrepancy.LineNo);
    }

    [Fact]
    public void Quantity_approved_earlier_cannot_be_invoiced_again()
    {
        var partlyApproved = Widget with { Approved = 5 };

        var result = Matcher.Match(InvoiceFor(40m, ("WID", 4, 10m)), [partlyApproved], isDuplicate: false);

        var discrepancy = Assert.Single(result);
        Assert.Equal(DiscrepancyCode.QuantityOverReceived, discrepancy.Code);
        Assert.Equal(3, discrepancy.Expected);
        Assert.Equal(4, discrepancy.Actual);
    }

    [Fact]
    public void Repeated_lines_share_the_received_quantity()
    {
        var result = Matcher.Match(
            InvoiceFor(100m, ("WID", 5, 10m), ("WID", 5, 10m)), [Widget], isDuplicate: false);

        var discrepancy = Assert.Single(result);
        Assert.Equal(2, discrepancy.LineNo);
        Assert.Equal(3, discrepancy.Expected);
    }

    [Theory]
    [InlineData("10.10", false)]
    [InlineData("9.90", false)]
    [InlineData("10.11", true)]
    [InlineData("9.89", true)]
    public void Price_must_be_within_one_percent(string price, bool mismatch)
    {
        var unitPrice = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        var result = Matcher.Match(InvoiceFor(unitPrice, ("WID", 1, unitPrice)), [Widget], isDuplicate: false);

        Assert.Equal(mismatch, result.Any(d => d.Code == DiscrepancyCode.PriceMismatch));
    }

    [Fact]
    public void Price_tolerance_is_configurable()
    {
        var result = Matcher.Match(
            InvoiceFor(10.40m, ("WID", 1, 10.40m)), [Widget], isDuplicate: false, priceTolerance: 0.05m);

        Assert.Empty(result);
    }

    [Theory]
    [InlineData("80.01", false)]
    [InlineData("80.02", true)]
    [InlineData("79.98", true)]
    public void Total_may_differ_by_at_most_one_cent(string total, bool mismatch)
    {
        var stated = decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture);

        var result = Matcher.Match(InvoiceFor(stated, ("WID", 8, 10m)), [Widget], isDuplicate: false);

        Assert.Equal(mismatch, result.Any(d => d.Code == DiscrepancyCode.TotalMismatch && d.LineNo is null));
    }

    [Fact]
    public void Duplicate_number_is_reported_at_invoice_level()
    {
        var result = Matcher.Match(InvoiceFor(10m, ("WID", 1, 10m)), [Widget], isDuplicate: true);

        var discrepancy = Assert.Single(result);
        Assert.Equal(DiscrepancyCode.DuplicateInvoiceNumber, discrepancy.Code);
        Assert.Null(discrepancy.LineNo);
    }
}
