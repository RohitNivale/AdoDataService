using System.Data;
using AdoDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoDataService.Data;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<PagedResult<Product>> GetPagedAsync(int page, int pageSize, int? categoryId, CancellationToken ct = default);
    Task<int> CreateAsync(ProductInput input, CancellationToken ct = default);
    Task<bool> UpdateAsync(int id, ProductInput input, CancellationToken ct = default);
    Task<bool> DeactivateAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// CONNECTED model: SqlConnection + SqlCommand + SqlDataReader, all parameterized.
/// </summary>
public class ProductRepository : IProductRepository
{
    private readonly ISqlConnectionFactory _factory;

    public ProductRepository(ISqlConnectionFactory factory) => _factory = factory;

    private const string SelectColumns =
        "p.Id, p.Name, p.CategoryId, c.Name AS CategoryName, p.Price, p.Stock, p.IsActive, p.CreatedAt";

    public async Task<Product?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        const string sql = $@"SELECT {SelectColumns}
                              FROM dbo.Products p
                              JOIN dbo.Categories c ON c.Id = p.CategoryId
                              WHERE p.Id = @Id AND p.IsActive = 1;";

        await using var conn = await _factory.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<PagedResult<Product>> GetPagedAsync(int page, int pageSize, int? categoryId, CancellationToken ct = default)
    {
        const string sql = $@"
            SELECT COUNT(*) FROM dbo.Products p
            WHERE p.IsActive = 1 AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId);

            SELECT {SelectColumns}
            FROM dbo.Products p
            JOIN dbo.Categories c ON c.Id = p.CategoryId
            WHERE p.IsActive = 1 AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
            ORDER BY p.Id
            OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;";

        await using var conn = await _factory.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@CategoryId", SqlDbType.Int).Value = (object?)categoryId ?? DBNull.Value;
        cmd.Parameters.Add("@Skip", SqlDbType.Int).Value = (page - 1) * pageSize;
        cmd.Parameters.Add("@Take", SqlDbType.Int).Value = pageSize;

        await using var reader = await cmd.ExecuteReaderAsync(ct);

        await reader.ReadAsync(ct);
        var total = reader.GetInt32(0);

        await reader.NextResultAsync(ct);
        var items = new List<Product>();
        while (await reader.ReadAsync(ct)) items.Add(Map(reader));

        return new PagedResult<Product> { Items = items, Page = page, PageSize = pageSize, TotalCount = total };
    }

    public async Task<int> CreateAsync(ProductInput input, CancellationToken ct = default)
    {
        const string sql = @"INSERT INTO dbo.Products (Name, CategoryId, Price, Stock)
                             OUTPUT INSERTED.Id
                             VALUES (@Name, @CategoryId, @Price, @Stock);";

        await using var conn = await _factory.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        AddInputParameters(cmd, input);
        return (int)(await cmd.ExecuteScalarAsync(ct))!;
    }

    public async Task<bool> UpdateAsync(int id, ProductInput input, CancellationToken ct = default)
    {
        const string sql = @"UPDATE dbo.Products
                             SET Name = @Name, CategoryId = @CategoryId, Price = @Price, Stock = @Stock
                             WHERE Id = @Id AND IsActive = 1;";

        await using var conn = await _factory.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        AddInputParameters(cmd, input);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    /// <summary>Soft delete so historical order lines keep a valid foreign key.</summary>
    public async Task<bool> DeactivateAsync(int id, CancellationToken ct = default)
    {
        const string sql = "UPDATE dbo.Products SET IsActive = 0 WHERE Id = @Id AND IsActive = 1;";

        await using var conn = await _factory.OpenAsync(ct);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    // ---- helpers ----
    private static void AddInputParameters(SqlCommand cmd, ProductInput input)
    {
        cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 200).Value = input.Name;
        cmd.Parameters.Add("@CategoryId", SqlDbType.Int).Value = input.CategoryId;
        var price = cmd.Parameters.Add("@Price", SqlDbType.Decimal);
        price.Precision = 18; price.Scale = 2; price.Value = input.Price;
        cmd.Parameters.Add("@Stock", SqlDbType.Int).Value = input.Stock;
    }

    private static Product Map(SqlDataReader r) => new()
    {
        Id = r.GetInt32(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        CategoryId = r.GetInt32(r.GetOrdinal("CategoryId")),
        CategoryName = r.GetString(r.GetOrdinal("CategoryName")),
        Price = r.GetDecimal(r.GetOrdinal("Price")),
        Stock = r.GetInt32(r.GetOrdinal("Stock")),
        IsActive = r.GetBoolean(r.GetOrdinal("IsActive")),
        CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
    };
}
