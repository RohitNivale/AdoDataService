using System.Data;
using AdoDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoDataService.Data;

public interface IOrderRepository
{
    Task<int> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken ct = default);
    Task<Order?> GetByIdAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Multi-table write wrapped in ONE SqlTransaction:
///   Orders (insert) + Products (stock decrement) + OrderItems (insert) + Orders (total update).
/// Any failure (e.g. insufficient stock) rolls everything back.
/// </summary>
public class OrderRepository : IOrderRepository
{
    private readonly ISqlConnectionFactory _factory;
    private readonly ILogger<OrderRepository> _logger;

    public OrderRepository(ISqlConnectionFactory factory, ILogger<OrderRepository> logger)
    {
        _factory = factory;
        _logger = logger;
    }

    public async Task<int> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken ct = default)
    {
        // Merge duplicate product lines so each product is handled once.
        var lines = request.Items
            .GroupBy(i => i.ProductId)
            .Select(g => (ProductId: g.Key, Quantity: g.Sum(x => x.Quantity)))
            .OrderBy(l => l.ProductId)            // consistent lock order reduces deadlocks
            .ToList();

        await using var conn = await _factory.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        try
        {
            // 1) Insert the order header.
            int orderId;
            await using (var cmd = new SqlCommand(
                @"INSERT INTO dbo.Orders (CustomerName, CustomerEmail)
                  OUTPUT INSERTED.Id
                  VALUES (@Name, @Email);", conn, tx))
            {
                cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 150).Value = request.CustomerName;
                cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 200).Value = request.CustomerEmail;
                orderId = (int)(await cmd.ExecuteScalarAsync(ct))!;
            }

            decimal total = 0;

            foreach (var (productId, qty) in lines)
            {
                // 2) Atomically decrement stock only if enough exists; OUTPUT returns the current price.
                decimal unitPrice;
                await using (var stockCmd = new SqlCommand(
                    @"UPDATE dbo.Products
                      SET Stock = Stock - @Qty
                      OUTPUT INSERTED.Price
                      WHERE Id = @ProductId AND IsActive = 1 AND Stock >= @Qty;", conn, tx))
                {
                    stockCmd.Parameters.Add("@Qty", SqlDbType.Int).Value = qty;
                    stockCmd.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;

                    var price = await stockCmd.ExecuteScalarAsync(ct);
                    if (price is null) throw new InsufficientStockException(productId);
                    unitPrice = (decimal)price;
                }

                // 3) Insert the order line.
                await using (var itemCmd = new SqlCommand(
                    @"INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
                      VALUES (@OrderId, @ProductId, @Qty, @UnitPrice);", conn, tx))
                {
                    itemCmd.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                    itemCmd.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;
                    itemCmd.Parameters.Add("@Qty", SqlDbType.Int).Value = qty;
                    var p = itemCmd.Parameters.Add("@UnitPrice", SqlDbType.Decimal);
                    p.Precision = 18; p.Scale = 2; p.Value = unitPrice;
                    await itemCmd.ExecuteNonQueryAsync(ct);
                }

                total += unitPrice * qty;
            }

            // 4) Update the order total.
            await using (var totalCmd = new SqlCommand(
                "UPDATE dbo.Orders SET TotalAmount = @Total WHERE Id = @Id;", conn, tx))
            {
                var p = totalCmd.Parameters.Add("@Total", SqlDbType.Decimal);
                p.Precision = 18; p.Scale = 2; p.Value = total;
                totalCmd.Parameters.Add("@Id", SqlDbType.Int).Value = orderId;
                await totalCmd.ExecuteNonQueryAsync(ct);
            }

            await tx.CommitAsync(ct);
            return orderId;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Order failed - rolling back transaction.");
            try { await tx.RollbackAsync(CancellationToken.None); }
            catch (Exception rbEx) { _logger.LogError(rbEx, "Rollback failed."); }
            throw;
        }
    }

    public async Task<Order?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        const string sql = @"
            SELECT Id, CustomerName, CustomerEmail, TotalAmount, Status, CreatedAt
            FROM dbo.Orders WHERE Id = @Id;

            SELECT oi.ProductId, p.Name, oi.Quantity, oi.UnitPrice
            FROM dbo.OrderItems oi JOIN dbo.Products p ON p.Id = oi.ProductId
            WHERE oi.OrderId = @Id;";

        await using var conn = await _factory.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;

        var order = new Order
        {
            Id = r.GetInt32(0),
            CustomerName = r.GetString(1),
            CustomerEmail = r.GetString(2),
            TotalAmount = r.GetDecimal(3),
            Status = r.GetString(4),
            CreatedAt = r.GetDateTime(5)
        };

        await r.NextResultAsync(ct);
        while (await r.ReadAsync(ct))
            order.Lines.Add(new OrderLine(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetDecimal(3)));

        return order;
    }
}
