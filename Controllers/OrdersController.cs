using AdoDataService.Data;
using AdoDataService.Models;
using AdoDataService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AdoDataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderRepository _repo;
    private readonly IDataCache _cache;

    public OrdersController(IOrderRepository repo, IDataCache cache)
    {
        _repo = repo;
        _cache = cache;
    }

    /// <summary>POST /api/orders - transactional: order + items + stock update, all or nothing.</summary>
    [HttpPost]
    public async Task<ActionResult<Order>> Place([FromBody] PlaceOrderRequest request, CancellationToken ct)
    {
        try
        {
            var id = await _repo.PlaceOrderAsync(request, ct);
            _cache.InvalidateAll();   // stock and sales data changed
            var order = await _repo.GetByIdAsync(id, ct);
            return CreatedAtAction(nameof(GetById), new { id }, order);
        }
        catch (InsufficientStockException ex)
        {
            return Conflict(new { error = ex.Message, rolledBack = true });
        }
    }

    /// <summary>GET /api/orders/3</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Order>> GetById(int id, CancellationToken ct)
    {
        var order = await _repo.GetByIdAsync(id, ct);
        return order is null ? NotFound() : Ok(order);
    }
}
