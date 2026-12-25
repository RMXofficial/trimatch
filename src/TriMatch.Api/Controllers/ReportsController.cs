using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TriMatch.Api.Data;

namespace TriMatch.Api.Controllers;

[ApiController, Route("api/reports")]
public class ReportsController(AppDbContext db) : ControllerBase
{
    [HttpGet("open-liabilities")]
    public Task<List<OpenLiability>> OpenLiabilities() =>
        db.Database.SqlQuery<OpenLiability>($"EXEC dbo.usp_OpenLiabilities").ToListAsync();
}
