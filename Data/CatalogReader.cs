using System.Data;
using AdoDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoDataService.Data;

public interface ICatalogReader
{
    CategoryWithProducts[] GetCatalog();
    List<SalesSummaryRow> GetSalesSummary(DateTime fromUtc, DateTime toUtc);
}

/// <summary>
/// DISCONNECTED model: SqlDataAdapter fills a DataSet / DataTable, the connection is
/// released immediately, and the data is shaped in memory (DataRelation, DataView, LINQ).
/// Ideal for read-heavy endpoints.
/// </summary>
public class CatalogReader : ICatalogReader
{
    private readonly ISqlConnectionFactory _factory;

    public CatalogReader(ISqlConnectionFactory factory) => _factory = factory;

    public CategoryWithProducts[] GetCatalog()
    {
        var ds = new DataSet("Catalog");

        // One round-trip, two result sets -> two tables in the DataSet.
        const string sql = @"
            SELECT Id, Name FROM dbo.Categories ORDER BY Name;
            SELECT Id, CategoryId, Name, Price, Stock
            FROM dbo.Products WHERE IsActive = 1 ORDER BY Name;";

        using (var conn = _factory.Create())            // adapter opens & closes the connection itself
        using (var adapter = new SqlDataAdapter(sql, conn))
        {
            adapter.TableMappings.Add("Table", "Categories");
            adapter.TableMappings.Add("Table1", "Products");
            adapter.Fill(ds);
        }

        // Parent/child relation, navigated entirely in memory.
        var categories = ds.Tables["Categories"]!;
        var products = ds.Tables["Products"]!;
        ds.Relations.Add("Category_Products", categories.Columns["Id"]!, products.Columns["CategoryId"]!);

        var result = new List<CategoryWithProducts>();
        foreach (DataRow cat in categories.Rows)
        {
            result.Add(new CategoryWithProducts
            {
                Id = cat.Field<int>("Id"),
                Name = cat.Field<string>("Name")!,
                Products = cat.GetChildRows("Category_Products")
                    .Select(p => new CatalogProduct(
                        p.Field<int>("Id"),
                        p.Field<string>("Name")!,
                        p.Field<decimal>("Price"),
                        p.Field<int>("Stock")))
                    .ToList()
            });
        }
        return result.ToArray();
    }

    public List<SalesSummaryRow> GetSalesSummary(DateTime fromUtc, DateTime toUtc)
    {
        const string sql = @"
            SELECT p.Id AS ProductId, p.Name AS ProductName,
                   SUM(oi.Quantity) AS UnitsSold,
                   SUM(oi.Quantity * oi.UnitPrice) AS Revenue
            FROM dbo.OrderItems oi
            JOIN dbo.Orders o   ON o.Id = oi.OrderId
            JOIN dbo.Products p ON p.Id = oi.ProductId
            WHERE o.CreatedAt >= @From AND o.CreatedAt < @To
            GROUP BY p.Id, p.Name;";

        var table = new DataTable("SalesSummary");

        using (var conn = _factory.Create())
        using (var cmd = new SqlCommand(sql, conn))
        {
            cmd.Parameters.Add("@From", SqlDbType.DateTime2).Value = fromUtc;
            cmd.Parameters.Add("@To", SqlDbType.DateTime2).Value = toUtc;
            using var adapter = new SqlDataAdapter(cmd);
            adapter.Fill(table);
        }

        // Sort in memory with a DataView (no extra DB call).
        var view = new DataView(table) { Sort = "Revenue DESC" };
        var rows = new List<SalesSummaryRow>();
        foreach (DataRowView drv in view)
        {
            rows.Add(new SalesSummaryRow(
                drv.Row.Field<int>("ProductId"),
                drv.Row.Field<string>("ProductName")!,
                drv.Row.Field<int>("UnitsSold"),
                drv.Row.Field<decimal>("Revenue")));
        }
        return rows;
    }
}
