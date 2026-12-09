using System.ComponentModel.DataAnnotations;

namespace AdoDataService.Models;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ProductInput
{
    [Required, StringLength(200)]
    public string Name { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Range(0, 1_000_000)]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue)]
    public int Stock { get; set; }
}

public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
}

// ---- Catalog (disconnected) shapes ----
public class CategoryWithProducts
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<CatalogProduct> Products { get; set; } = new();
}

public record CatalogProduct(int Id, string Name, decimal Price, int Stock);

public record SalesSummaryRow(int ProductId, string ProductName, int UnitsSold, decimal Revenue);

// ---- Orders ----
public class PlaceOrderRequest
{
    [Required, StringLength(150)]
    public string CustomerName { get; set; } = "";

    [Required, EmailAddress, StringLength(200)]
    public string CustomerEmail { get; set; } = "";

    [Required, MinLength(1)]
    public List<OrderLineRequest> Items { get; set; } = new();
}

public class OrderLineRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 10_000)]
    public int Quantity { get; set; }
}

public class Order
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public List<OrderLine> Lines { get; set; } = new();
}

public record OrderLine(int ProductId, string ProductName, int Quantity, decimal UnitPrice);

// ---- Domain exceptions ----
public class InsufficientStockException : Exception
{
    public InsufficientStockException(int productId)
        : base($"Product {productId} does not exist, is inactive, or has insufficient stock.") { }
}
