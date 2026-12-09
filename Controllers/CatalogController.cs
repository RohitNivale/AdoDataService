using AdoDataService.Data;
using AdoDataService.Models;
using AdoDataService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AdoDataService.Controllers;

/// <summary>Read-heavy endpoints backed by the disconnected (DataSet) reader + memory cache.</summary>
[ApiController]
[Route("api/[controller]")]
public class CatalogController : ControllerBase
{
    private readonly ICatalogReader _reader;
    private readonly IDataCache _cache;

    public CatalogController(ICatalogReader reader, IDataCache cache)
    {
        _reader = reader;
        _cache = cache;
    }

    /// <summary>GET /api/catalog - categories with nested products.</summary>
    [HttpGet]
    public async Task<ActionResult<CategoryWithProducts[]>> GetCatalog()
    {
        var (value, hit) = await _cache.GetOrCreateAsync(
            "catalog:all", TimeSpan.FromSeconds(_cache.Settings.CatalogExpirationSeconds),
            () => Task.Run(() => _reader.GetCatalog()));

        Response.Headers["X-Cache"] = hit ? "HIT" : "MISS";
        return Ok(value);
    }

    /// <summary>GET /api/catalog/sales-summary?from=2025-01-01&amp;to=2030-01-01</summary>
    [HttpGet("sales-summary")]
    public async Task<ActionResult<List<SalesSummaryRow>>> GetSalesSummary(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var f = (from ?? DateTime.UtcNow.AddDays(-30)).Date;
        var t = (to ?? DateTime.UtcNow.AddDays(1)).Date;
        if (t <= f) return BadRequest(new { error = "'to' must be after 'from'." });

        var (value, hit) = await _cache.GetOrCreateAsync(
            $"catalog:sales:{f:yyyyMMdd}:{t:yyyyMMdd}",
            TimeSpan.FromSeconds(_cache.Settings.SalesSummaryExpirationSeconds),
            () => Task.Run(() => _reader.GetSalesSummary(f, t)));

        Response.Headers["X-Cache"] = hit ? "HIT" : "MISS";
        return Ok(value);
    }
}
