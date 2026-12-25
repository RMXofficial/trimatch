using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TriMatch.Domain;

namespace TriMatch.Api.Data;

/// <summary>Fictional demo data: three users, a small catalogue and one partly received order.</summary>
public static class Seeder
{
    public const string DemoPassword = "Demo123!";

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync())
            return;

        var hasher = new PasswordHasher<User>();
        foreach (var role in new[] { Roles.Purchasing, Roles.Warehouse, Roles.Finance })
        {
            var user = new User { Email = $"{role.ToLowerInvariant()}@trimatch.test", Role = role };
            user.PasswordHash = hasher.HashPassword(user, DemoPassword);
            db.Users.Add(user);
        }

        var supplier = new Supplier { Name = "Lakeside Office Supply" };
        db.Suppliers.AddRange(supplier,
            new Supplier { Name = "Brightwell Electronics" },
            new Supplier { Name = "Oakfield Furniture" });

        var paper = new Product { Sku = "PAP-A4", Name = "A4 copy paper, box" };
        var toner = new Product { Sku = "TON-BLK", Name = "Black toner cartridge" };
        var stapler = new Product { Sku = "STP-001", Name = "Desktop stapler" };
        db.Products.AddRange(paper, toner, stapler,
            new Product { Sku = "CHR-ERG", Name = "Ergonomic office chair" },
            new Product { Sku = "MON-24", Name = "24-inch monitor" },
            new Product { Sku = "CAB-HDMI", Name = "HDMI cable, 2 m" });

        var now = DateTimeOffset.UtcNow;
        PurchaseOrderLine Line(int lineNo, Product product, decimal quantity, decimal price, decimal received)
        {
            var line = new PurchaseOrderLine
            {
                LineNo = lineNo, Product = product, Quantity = quantity, UnitPrice = price
            };
            if (received > 0)
                line.Receipts.Add(new GoodsReceipt
                {
                    Quantity = received, ReceivedAt = now, ReceivedBy = "warehouse@trimatch.test"
                });
            return line;
        }

        // Gets the number PO-1001 from the database sequence.
        db.PurchaseOrders.Add(new PurchaseOrder
        {
            Supplier = supplier,
            CreatedAt = now,
            Lines =
            [
                Line(1, paper, quantity: 100, price: 22.50m, received: 60),
                Line(2, toner, quantity: 20, price: 54.00m, received: 20),
                Line(3, stapler, quantity: 10, price: 8.40m, received: 0)
            ]
        });

        await db.SaveChangesAsync();
    }
}
