using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TriMatch.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class OpenLiabilitiesProcedure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Per supplier: what is approved (there are no payments yet, so all of it is unpaid),
            // what waits for Finance, and the value of goods received that no approved invoice covers.
            migrationBuilder.Sql("""
                CREATE PROCEDURE dbo.usp_OpenLiabilities
                AS
                BEGIN
                    SET NOCOUNT ON;

                    WITH InvoiceTotals AS
                    (
                        SELECT o.SupplierId,
                               SUM(CASE WHEN i.Status IN ('Approved', 'ApprovedWithOverride') THEN i.Total ELSE 0 END) AS ApprovedUnpaid,
                               SUM(CASE WHEN i.Status = 'NeedsReview' THEN i.Total ELSE 0 END) AS NeedsReview
                        FROM dbo.Invoices AS i
                        JOIN dbo.PurchaseOrders AS o ON o.Id = i.PurchaseOrderId
                        GROUP BY o.SupplierId
                    ),
                    Received AS
                    (
                        SELECT PurchaseOrderLineId, SUM(Quantity) AS Quantity
                        FROM dbo.GoodsReceipts
                        GROUP BY PurchaseOrderLineId
                    ),
                    Invoiced AS
                    (
                        SELECT l.PurchaseOrderLineId, SUM(l.Quantity) AS Quantity
                        FROM dbo.InvoiceLines AS l
                        JOIN dbo.Invoices AS i ON i.Id = l.InvoiceId
                        WHERE i.Status IN ('Approved', 'ApprovedWithOverride')
                        GROUP BY l.PurchaseOrderLineId
                    ),
                    NotInvoiced AS
                    (
                        SELECT o.SupplierId,
                               SUM(CASE WHEN r.Quantity > ISNULL(v.Quantity, 0)
                                        THEN (r.Quantity - ISNULL(v.Quantity, 0)) * l.UnitPrice
                                        ELSE 0 END) AS Amount
                        FROM dbo.PurchaseOrderLines AS l
                        JOIN dbo.PurchaseOrders AS o ON o.Id = l.PurchaseOrderId
                        JOIN Received AS r ON r.PurchaseOrderLineId = l.Id
                        LEFT JOIN Invoiced AS v ON v.PurchaseOrderLineId = l.Id
                        GROUP BY o.SupplierId
                    )
                    SELECT s.Id AS SupplierId,
                           s.Name AS SupplierName,
                           CAST(ISNULL(t.ApprovedUnpaid, 0) AS decimal(18, 2)) AS ApprovedUnpaid,
                           CAST(ISNULL(t.NeedsReview, 0) AS decimal(18, 2)) AS NeedsReview,
                           CAST(ISNULL(n.Amount, 0) AS decimal(18, 2)) AS ReceivedNotInvoiced
                    FROM dbo.Suppliers AS s
                    LEFT JOIN InvoiceTotals AS t ON t.SupplierId = s.Id
                    LEFT JOIN NotInvoiced AS n ON n.SupplierId = s.Id
                    ORDER BY s.Name;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("DROP PROCEDURE dbo.usp_OpenLiabilities;");
    }
}
