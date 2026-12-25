using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TriMatch.Api.Data;

namespace TriMatch.Api.Controllers;

[ApiController, Route("api")]
public class CatalogController(AppDbContext db) : ControllerBase
{
    [HttpGet("suppliers")]
    public Task<List<SupplierDto>> Suppliers() =>
        db.Suppliers.OrderBy(s => s.Name).Select(s => new SupplierDto(s.Id, s.Name)).ToListAsync();

    [HttpGet("products")]
    public Task<List<ProductDto>> Products() =>
        db.Products.OrderBy(p => p.Sku).Select(p => new ProductDto(p.Id, p.Sku, p.Name)).ToListAsync();
}
