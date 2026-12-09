using Microsoft.Data.SqlClient;

namespace AdoDataService.Data;

/// <summary>Creates the database, tables and seed data if they do not exist.</summary>
public static class DbInitializer
{
    private static readonly string[] Statements =
    {
        @"IF OBJECT_ID('dbo.Categories') IS NULL
          CREATE TABLE dbo.Categories (
              Id   INT IDENTITY(1,1) PRIMARY KEY,
              Name NVARCHAR(100) NOT NULL UNIQUE
          );",

        @"IF OBJECT_ID('dbo.Products') IS NULL
          CREATE TABLE dbo.Products (
              Id         INT IDENTITY(1,1) PRIMARY KEY,
              Name       NVARCHAR(200) NOT NULL,
              CategoryId INT NOT NULL REFERENCES dbo.Categories(Id),
              Price      DECIMAL(18,2) NOT NULL CHECK (Price >= 0),
              Stock      INT NOT NULL CHECK (Stock >= 0),
              IsActive   BIT NOT NULL DEFAULT 1,
              CreatedAt  DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
          );",

        @"IF OBJECT_ID('dbo.Orders') IS NULL
          CREATE TABLE dbo.Orders (
              Id            INT IDENTITY(1,1) PRIMARY KEY,
              CustomerName  NVARCHAR(150) NOT NULL,
              CustomerEmail NVARCHAR(200) NOT NULL,
              TotalAmount   DECIMAL(18,2) NOT NULL DEFAULT 0,
              Status        NVARCHAR(30)  NOT NULL DEFAULT 'Placed',
              CreatedAt     DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
          );",

        @"IF OBJECT_ID('dbo.OrderItems') IS NULL
          CREATE TABLE dbo.OrderItems (
              Id        INT IDENTITY(1,1) PRIMARY KEY,
              OrderId   INT NOT NULL REFERENCES dbo.Orders(Id),
              ProductId INT NOT NULL REFERENCES dbo.Products(Id),
              Quantity  INT NOT NULL CHECK (Quantity > 0),
              UnitPrice DECIMAL(18,2) NOT NULL
          );",

        @"IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
          BEGIN
              INSERT INTO dbo.Categories (Name) VALUES ('Electronics'), ('Books'), ('Home');
              INSERT INTO dbo.Products (Name, CategoryId, Price, Stock) VALUES
                  ('Wireless Mouse', 1, 24.99, 100),
                  ('Mechanical Keyboard', 1, 89.50, 40),
                  ('USB-C Hub', 1, 39.00, 60),
                  ('ADO.NET in Depth', 2, 45.00, 25),
                  ('Clean Architecture', 2, 38.00, 30),
                  ('Desk Lamp', 3, 19.99, 75),
                  ('Coffee Mug', 3, 7.50, 200);
          END"
    };

    public static async Task InitializeAsync(string connectionString, ILogger logger)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var dbName = builder.InitialCatalog;

        // 1) Create the database via master (parameters can't be used for identifiers, so QUOTENAME is used).
        var master = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
        await using (var conn = new SqlConnection(master.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(
    @"IF DB_ID(@db) IS NULL
      BEGIN
          DECLARE @sql NVARCHAR(300) = N'CREATE DATABASE ' + QUOTENAME(@db);
          EXEC(@sql);
      END;", conn);
            cmd.Parameters.AddWithValue("@db", dbName);
            await cmd.ExecuteNonQueryAsync();
        }

        // 2) Create schema + seed.
        await using (var conn = new SqlConnection(connectionString))
        {
            await conn.OpenAsync();
            foreach (var sql in Statements)
            {
                await using var cmd = new SqlCommand(sql, conn);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        logger.LogInformation("Database '{Db}' is ready.", dbName);
    }
}
