using System.Net;
using System.Net.Http.Json;
using TriMatch.Api;
using TriMatch.Api.Services;
using TriMatch.Domain;

namespace TriMatch.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Wrong_password_and_missing_token_are_rejected_with_problem_details()
    {
        var client = factory.CreateClient();

        var login = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("finance@trimatch.test", "nope"));
        var anonymous = await client.GetAsync("/api/invoices");

        foreach (var response in new[] { login, anonymous })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData("warehouse", "/api/purchase-orders")]
    [InlineData("purchasing", "/api/purchase-orders/1/receipts")]
    [InlineData("purchasing", "/api/invoices")]
    [InlineData("warehouse", "/api/invoices/1/approve")]
    [InlineData("warehouse", "/api/invoices/1/reject")]
    public async Task Each_role_is_limited_to_its_own_actions(string role, string url)
    {
        var client = await factory.SignInAsync(role);

        var response = await client.PostAsJsonAsync(url, new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Order_moves_from_open_to_received_and_cannot_be_over_received()
    {
        var order = await CreateOrderAsync(quantity: 10, price: 5m, received: 0);
        var warehouse = await factory.SignInAsync("warehouse");
        var url = $"/api/purchase-orders/{order.Id}/receipts";
        Assert.Equal(PurchaseOrderStatus.Open, order.Status);
        Assert.Equal(50m, order.Total);

        var partial = await ReadAsync<OrderDetail>(
            await warehouse.PostAsJsonAsync(url, new ReceiptRequest([new(1, 4)])));
        var tooMany = await warehouse.PostAsJsonAsync(url, new ReceiptRequest([new(1, 7)]));
        var rest = await ReadAsync<OrderDetail>(
            await warehouse.PostAsJsonAsync(url, new ReceiptRequest([new(1, 6)])));

        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, partial.Status);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(PurchaseOrderStatus.Received, rest.Status);
        Assert.Equal(10, rest.Lines.Single().Received);
    }

    [Fact]
    public async Task Invalid_input_is_a_validation_problem()
    {
        var purchasing = await factory.SignInAsync("purchasing");

        var noLines = await purchasing.PostAsJsonAsync("/api/purchase-orders", new CreateOrderRequest(1, []));
        var negative = await purchasing.PostAsJsonAsync(
            "/api/purchase-orders", new CreateOrderRequest(1, [new(1, -1, 5m)]));

        Assert.Equal(HttpStatusCode.BadRequest, noLines.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.Equal("application/problem+json", negative.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Matching_invoice_is_approved_automatically_and_counts_as_invoiced()
    {
        var order = await CreateOrderAsync(quantity: 10, price: 5m, received: 10);
        var finance = await factory.SignInAsync("finance");

        var invoice = await SubmitAsync(finance, order.Id, quantity: 4, price: 5m);
        var after = await finance.GetFromJsonAsync<OrderDetail>($"/api/purchase-orders/{order.Id}", ApiFactory.Json);

        Assert.Equal(InvoiceStatus.Approved, invoice.Status);
        Assert.Empty(invoice.Discrepancies);
        Assert.Equal(["Submitted", "Approved"], invoice.History.Select(h => h.Action));
        Assert.Equal(4, after!.Lines.Single().Invoiced);
    }

    [Fact]
    public async Task Mismatch_waits_for_finance_and_needs_a_comment_to_be_approved()
    {
        var order = await CreateOrderAsync(quantity: 10, price: 5m, received: 10);
        var finance = await factory.SignInAsync("finance");
        var invoice = await SubmitAsync(finance, order.Id, quantity: 4, price: 6m);
        var url = $"/api/invoices/{invoice.Id}/approve";

        var noComment = await finance.PostAsJsonAsync(url, new DecisionRequest("  "));
        var approved = await ReadAsync<InvoiceDetail>(
            await finance.PostAsJsonAsync(url, new DecisionRequest("Agreed new price")));
        var again = await finance.PostAsJsonAsync(url, new DecisionRequest("Twice"));

        Assert.Equal(InvoiceStatus.NeedsReview, invoice.Status);
        Assert.Equal(DiscrepancyCode.PriceMismatch, invoice.Discrepancies.Single().Code);
        Assert.Equal(HttpStatusCode.BadRequest, noComment.StatusCode);
        Assert.Equal(InvoiceStatus.ApprovedWithOverride, approved.Status);
        Assert.Equal("Agreed new price", approved.History.Last().Comment);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Rejected_invoice_does_not_use_up_received_quantity()
    {
        var order = await CreateOrderAsync(quantity: 10, price: 5m, received: 10);
        var finance = await factory.SignInAsync("finance");
        var wrong = await SubmitAsync(finance, order.Id, quantity: 10, price: 9m, number: "R-1");

        var rejected = await ReadAsync<InvoiceDetail>(await finance.PostAsJsonAsync(
            $"/api/invoices/{wrong.Id}/reject", new DecisionRequest("Wrong price")));
        var corrected = await SubmitAsync(finance, order.Id, quantity: 10, price: 5m, number: "R-1");

        Assert.Equal(InvoiceStatus.Rejected, rejected.Status);
        Assert.Equal(InvoiceStatus.Approved, corrected.Status);
    }

    [Fact]
    public async Task Same_number_from_the_same_supplier_is_a_duplicate_even_on_another_order()
    {
        var first = await CreateOrderAsync(quantity: 5, price: 5m, received: 5);
        var second = await CreateOrderAsync(quantity: 5, price: 5m, received: 5);
        var finance = await factory.SignInAsync("finance");

        await SubmitAsync(finance, first.Id, quantity: 1, price: 5m, number: "DUP-1");
        var duplicate = await SubmitAsync(finance, second.Id, quantity: 1, price: 5m, number: "DUP-1");

        Assert.Equal(DiscrepancyCode.DuplicateInvoiceNumber, duplicate.Discrepancies.Single().Code);
        var waiting = await finance.GetFromJsonAsync<List<InvoiceSummary>>(
            "/api/invoices?status=NeedsReview", ApiFactory.Json);
        Assert.Contains(waiting!, i => i.Id == duplicate.Id);
    }

    [Fact]
    public async Task Invoices_submitted_at_the_same_time_cannot_both_claim_the_received_quantity()
    {
        var order = await CreateOrderAsync(quantity: 10, price: 5m, received: 10);
        var finance = await factory.SignInAsync("finance");

        var invoices = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => SubmitAsync(finance, order.Id, quantity: 10, price: 5m)));

        Assert.Single(invoices, i => i.Status == InvoiceStatus.Approved);
        Assert.All(invoices.Where(i => i.Status == InvoiceStatus.NeedsReview), i =>
            Assert.Equal(DiscrepancyCode.QuantityOverReceived, i.Discrepancies.Single().Code));
    }

    [Fact]
    public async Task Approving_after_the_quantity_was_used_up_shows_the_new_discrepancy_first()
    {
        var order = await CreateOrderAsync(quantity: 10, price: 5m, received: 10);
        var finance = await factory.SignInAsync("finance");
        // Both need review because of the price; each on its own fits the received quantity.
        var invoices = new[]
        {
            await SubmitAsync(finance, order.Id, quantity: 10, price: 6m),
            await SubmitAsync(finance, order.Id, quantity: 10, price: 6m)
        };

        var responses = await Task.WhenAll(invoices.Select(i => finance.PostAsJsonAsync(
            $"/api/invoices/{i.Id}/approve", new DecisionRequest("Price accepted"))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var loser = invoices[Array.FindIndex(responses, r => r.StatusCode == HttpStatusCode.Conflict)];
        var reloaded = await finance.GetFromJsonAsync<InvoiceDetail>($"/api/invoices/{loser.Id}", ApiFactory.Json);
        Assert.Equal(InvoiceStatus.NeedsReview, reloaded!.Status);
        Assert.Contains(reloaded.Discrepancies, d => d.Code == DiscrepancyCode.QuantityOverReceived);

        // Having seen it, Finance may still override.
        var overridden = await finance.PostAsJsonAsync(
            $"/api/invoices/{loser.Id}/approve", new DecisionRequest("Goods confirmed by phone"));
        Assert.Equal(HttpStatusCode.OK, overridden.StatusCode);
    }

    [Fact]
    public async Task Open_liabilities_come_from_the_stored_procedure()
    {
        const int supplierId = 3; // No other test orders from this supplier.
        var finance = await factory.SignInAsync("finance");
        var order = await CreateOrderAsync(quantity: 20, price: 10m, received: 15, supplierId);

        await SubmitAsync(finance, order.Id, quantity: 5, price: 10m);  // approved: 50
        await SubmitAsync(finance, order.Id, quantity: 2, price: 12m);  // needs review: 24

        var report = await finance.GetFromJsonAsync<List<OpenLiability>>(
            "/api/reports/open-liabilities", ApiFactory.Json);
        var row = report!.Single(r => r.SupplierId == supplierId);
        Assert.Equal(50m, row.ApprovedUnpaid);
        Assert.Equal(24m, row.NeedsReview);
        Assert.Equal(100m, row.ReceivedNotInvoiced); // (15 received - 5 approved) x 10
    }

    [Fact]
    public async Task Sample_files_are_read_by_the_rule_parser_and_match_the_seeded_order()
    {
        var finance = await factory.SignInAsync("finance");
        var orders = await finance.GetFromJsonAsync<List<OrderSummary>>("/api/purchase-orders", ApiFactory.Json);
        var seeded = orders!.Single(o => o.Number == "PO-1001");
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, seeded.Status);

        async Task<InvoiceDetail> UploadAndSubmitAsync(string sample)
        {
            var bytes = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "samples", sample));
            var extraction = await ReadAsync<Extraction>(await UploadAsync(finance, bytes, sample));
            Assert.Equal("rules", extraction.Source);
            Assert.Empty(extraction.Warnings);

            return await ReadAsync<InvoiceDetail>(await finance.PostAsJsonAsync("/api/invoices",
                new CreateInvoiceRequest(seeded.Id, extraction.Number!, extraction.Total!.Value,
                    extraction.Lines.Select(l => new CreateInvoiceLine(
                        l.Sku, l.Description, l.Quantity, l.UnitPrice)).ToList())));
        }

        var match = await UploadAndSubmitAsync("invoice-match.txt");
        var mismatch = await UploadAndSubmitAsync("invoice-mismatch.txt");

        Assert.Equal(InvoiceStatus.Approved, match.Status);
        Assert.Equal(
            [
                DiscrepancyCode.QuantityOverReceived, DiscrepancyCode.PriceMismatch,
                DiscrepancyCode.ProductNotOnOrder, DiscrepancyCode.TotalMismatch
            ],
            mismatch.Discrepancies.Select(d => d.Code));
    }

    [Fact]
    public async Task Upload_without_a_key_explains_what_it_cannot_read()
    {
        var finance = await factory.SignInAsync("finance");

        var pdf = await ReadAsync<Extraction>(await UploadAsync(finance, "%PDF-1.7"u8.ToArray(), "a.pdf"));
        var image = await UploadAsync(finance, [1, 2, 3], "a.png");
        var tooBig = await UploadAsync(finance, new byte[5 * 1024 * 1024 + 1], "a.txt");

        Assert.Empty(pdf.Lines);
        Assert.NotEmpty(pdf.Warnings);
        Assert.Equal(HttpStatusCode.BadRequest, image.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooBig.StatusCode);
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] content, string fileName) =>
        client.PostAsync("/api/invoices/extract",
            new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName } });

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode,
            $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;
    }

    /// <summary>A one-line order for product 1, with some of it already received.</summary>
    private async Task<OrderDetail> CreateOrderAsync(
        decimal quantity, decimal price, decimal received, int supplierId = 2)
    {
        var purchasing = await factory.SignInAsync("purchasing");
        var order = await ReadAsync<OrderDetail>(await purchasing.PostAsJsonAsync(
            "/api/purchase-orders", new CreateOrderRequest(supplierId, [new(1, quantity, price)])));
        if (received == 0)
            return order;

        var warehouse = await factory.SignInAsync("warehouse");
        return await ReadAsync<OrderDetail>(await warehouse.PostAsJsonAsync(
            $"/api/purchase-orders/{order.Id}/receipts", new ReceiptRequest([new(1, received)])));
    }

    private static async Task<InvoiceDetail> SubmitAsync(
        HttpClient finance, int orderId, decimal quantity, decimal price, string? number = null)
    {
        return await ReadAsync<InvoiceDetail>(await finance.PostAsJsonAsync("/api/invoices",
            new CreateInvoiceRequest(orderId, number ?? Guid.NewGuid().ToString("N"), quantity * price,
                [new("PAP-A4", "Paper", quantity, price)]))); // Product 1.
    }
}
