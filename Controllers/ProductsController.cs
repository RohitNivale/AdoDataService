using AdoDataService.Data;
using AdoDataService.Models;
using AdoDataService.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace AdoDataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly IProductRepository _repo;
    private readonly IDataCache _cache;

    public ProductsController(IProductRepository repo, IDataCache cache)
    {
        _repo = repo;
        _cache = cache;
    }

    /// <summary>GET /api/products?page=1&amp;pageSize=10&amp;categoryId=1  (cached)</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<Product>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] int? categoryId = null,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var key = $"products:list:{page}:{pageSize}:{categoryId}";
        var (value, hit) = await _cache.GetOrCreateAsync(
            key, TimeSpan.FromSeconds(_cache.Settings.ProductExpirationSeconds),
            () => _repo.GetPagedAsync(page, pageSize, categoryId, ct));

        Response.Headers["X-Cache"] = hit ? "HIT" : "MISS";
        return Ok(value);
    }

    /// <summary>GET /api/products/5  (cached)</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Product>> GetById(int id, CancellationToken ct)
    {
        var (value, hit) = await _cache.GetOrCreateAsync(
            $"products:{id}", TimeSpan.FromSeconds(_cache.Settings.ProductExpirationSeconds),
            () => _repo.GetByIdAsync(id, ct));

        Response.Headers["X-Cache"] = hit ? "HIT" : "MISS";
        return value is null ? NotFound() : Ok(value);
    }

    /// <summary>POST /api/products</summary>
    [HttpPost]
    public async Task<ActionResult<Product>> Create([FromBody] ProductInput input, CancellationToken ct)
    {
        try
        {
            var id = await _repo.CreateAsync(input, ct);
            _cache.InvalidateAll();
            var created = await _repo.GetByIdAsync(id, ct);
            return CreatedAtAction(nameof(GetById), new { id }, created);
        }
        catch (SqlException ex) when (ex.Number == 547) // FK violation
        {
            return BadRequest(new { error = $"Category {input.CategoryId} does not exist." });
        }
    }

    /// <summary>PUT /api/products/5</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProductInput input, CancellationToken ct)
    {
        try
        {
            if (!await _repo.UpdateAsync(id, input, ct)) return NotFound();
            _cache.InvalidateAll();
            return NoContent();
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return BadRequest(new { error = $"Category {input.CategoryId} does not exist." });
        }
    }

    /// <summary>DELETE /api/products/5  (soft delete)</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!await _repo.DeactivateAsync(id, ct)) return NotFound();
        _cache.InvalidateAll();
        return NoContent();
    }
}
