# ADO.NET Data Service with Caching and Web API

An ASP.NET Core Web API built with **.NET 8, C#, ADO.NET, and SQL Server**. This project demonstrates database connectivity, product management, disconnected data retrieval, transactional order processing, REST API development, and configurable in-memory caching.

## Features

- **Product CRUD Operations:** Create, retrieve, update, and soft-delete products using ADO.NET.
- **SQL Server Integration:** Connects to SQL Server using `SqlConnection` and `SqlCommand`.
- **Parameterized Queries:** Uses typed SQL parameters for safer database operations.
- **Disconnected Data Access:** Uses `SqlDataAdapter`, `DataSet`, `DataTable`, `DataRelation`, and `DataView`.
- **RESTful Web API:** Provides endpoints for products, catalogs, sales summaries, and orders.
- **Order Processing:** Uses SQL transactions to maintain data consistency across multiple tables.
- **Stock Validation:** Prevents orders when product stock is insufficient and rolls back failed transactions.
- **In-Memory Caching:** Uses `IMemoryCache` with configurable expiration times.
- **Cache Invalidation:** Clears cached data after database updates.
- **Swagger Documentation:** Provides an interface to explore and test API endpoints.
- **Automatic Database Setup:** Creates the database, tables, and initial sample records on startup.

## Technologies Used

- C#
- ASP.NET Core Web API
- .NET 8
- ADO.NET
- Microsoft SQL Server
- SQL Server Client (`Microsoft.Data.SqlClient`)
- IMemoryCache
- Swagger / OpenAPI
- Visual Studio / Visual Studio Code

## Project Structure

```text
AdoDataService/
│
├── Controllers/
│   ├── CatalogController.cs
│   ├── ProductsController.cs
│   └── OrdersController.cs
│
├── Data/
│   ├── DbInitializer.cs
│   ├── CatalogReader.cs
│   ├── OrderRepository.cs
│   ├── ProductRepository.cs
│   └── SqlConnectionFactory.cs
│
├── Models/
│   └── Models.cs
│
├── Services/
│   └── DataCache.cs
│
├── Properties/
├── Database/
├── appsettings.json
├── Program.cs
├── requests.http
└── AdoDataService.csproj
```

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/products` | Get paginated products |
| GET | `/api/products/{id}` | Get product by ID |
| POST | `/api/products` | Create a product |
| PUT | `/api/products/{id}` | Update a product |
| DELETE | `/api/products/{id}` | Soft-delete a product |
| GET | `/api/catalog` | Get categories with products |
| GET | `/api/catalog/sales-summary` | Get sales summary |
| POST | `/api/orders` | Place an order |
| GET | `/api/orders/{id}` | Get order details |

## Requirements

- .NET 8 SDK
- Microsoft SQL Server (LocalDB, SQL Server Express, Docker, or full SQL Server)
- Visual Studio or Visual Studio Code
- SQL Server connection details

## How to Run the Project

1. Clone the repository:

```bash
git clone https://github.com/YOUR-USERNAME/ADO.NET-Data-Service.git
```

2. Open the project folder:

```bash
cd ADO.NET-Data-Service/AdoDataService
```

3. Restore dependencies:

```bash
dotnet restore
```

4. Configure the SQL Server connection string using your own database details. The application expects a connection string named `DefaultConnection`. Do not publish real database passwords in GitHub.

5. Run the application:

```bash
dotnet run
```

6. Open Swagger in your browser:

```text
http://localhost:5000/swagger
```

The database, tables, and sample records are initialized automatically when the application starts, provided the SQL Server connection is configured and the SQL Server account has the required permissions.

## Caching

The application uses `IMemoryCache` to improve performance for frequently requested data.

- Product cache expiration: 30 seconds
- Catalog cache expiration: 60 seconds
- Sales summary cache expiration: 120 seconds
- `X-Cache` response header indicates `HIT` or `MISS`.
- Database write operations invalidate cached data.

## Learning Outcomes

This project demonstrates practical implementation of ADO.NET connected and disconnected data access, SQL Server database operations, REST API development, transaction management, error handling, and caching in ASP.NET Core.

## Author

**Developed as a practical project to demonstrate ADO.NET database programming and ASP.NET Core Web API development.**

**Swagger UI – AdoDataService API Overview**
<img width="1340" height="632" alt="Screenshot 2026-12-09 194519" src="https://github.com/user-attachments/assets/70cc2b5c-828f-4230-9caf-dd88061d591e" />

**Catalog API – GET All Catalog Records**


