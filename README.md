# ADO.NET Data Service with Caching and Web API

An ASP.NET Core (.NET 8) Web API with a hand-written ADO.NET data layer (no EF/Dapper), in-memory caching with configurable expiration, and transactional order processing.

## Requirements mapping

| Requirement | Where |
|---|---|
| CRUD repository with `SqlConnection` / `SqlCommand`, parameterized | `Data/ProductRepository.cs` |
| Disconnected retrieval with `SqlDataAdapter` + `DataSet` | `Data/CatalogReader.cs` (DataSet with `DataRelation`; DataTable + `DataView`) |
| Transaction across multiple tables (commit / rollback) | `Data/OrderRepository.cs` (`Orders`, `Products`, `OrderItems`) |
| 3+ REST endpoints returning JSON | `Controllers/` - 11 endpoints (see below) |
| Memory cache with configurable expiration | `Services/DataCache.cs`, `appsettings.json` -> `CacheSettings` |

## Run it

Prerequisites: .NET 8 SDK and SQL Server (LocalDB, Express, Docker, or full).

```bash
cd AdoDataService
dotnet restore
dotnet run
```

Swagger UI opens at `http://localhost:<port>/swagger` (Development environment). The database, tables and seed data are created automatically on first start.

**Different SQL Server?** Edit `ConnectionStrings:DefaultConnection` in `appsettings.json`. Example for Docker:

```bash
docker run -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Your_strong_Passw0rd' -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
```
```
Server=localhost,1433;Database=AdoDataServiceDb;User Id=sa;Password=Your_strong_Passw0rd;TrustServerCertificate=True;
```

## Endpoints

| Method | Route | Notes |
|---|---|---|
| GET | `/api/products?page&pageSize&categoryId` | Connected reader, paged, cached |
| GET | `/api/products/{id}` | Cached |
| POST | `/api/products` | Create, invalidates cache |
| PUT | `/api/products/{id}` | Update, invalidates cache |
| DELETE | `/api/products/{id}` | Soft delete, invalidates cache |
| GET | `/api/catalog` | DataSet + DataRelation -> categories with nested products, cached |
| GET | `/api/catalog/sales-summary?from&to` | DataTable + DataView, cached |
| POST | `/api/orders` | Transaction; 409 + full rollback on insufficient stock |
| GET | `/api/orders/{id}` | Order with lines |

Use `requests.http` (VS / VS Code REST Client) or Swagger to try them.

## Caching

- `IMemoryCache` wrapped by `DataCache`; TTLs come from `CacheSettings` in `appsettings.json` (`ProductExpirationSeconds`, `CatalogExpirationSeconds`, `SalesSummaryExpirationSeconds`).
- Every cached GET returns `X-Cache: MISS` the first time and `X-Cache: HIT` afterwards.
- Writes (create/update/delete/place order) evict all cached entries through a change token, so clients never read stale stock or prices.
- A per-key `SemaphoreSlim` prevents cache stampedes (concurrent misses hitting the DB).

## Security and integrity notes

- Every query uses typed `SqlParameter`s - no string concatenation of user input.
- The order transaction decrements stock with `UPDATE ... WHERE Stock >= @Qty ... OUTPUT INSERTED.Price`, which is atomic and prevents overselling under concurrency. Lines are processed in product-id order to reduce deadlock risk.
- DB `CHECK` and `FOREIGN KEY` constraints back up the API validation (DataAnnotations).

## Demonstrating rollback

1. `POST /api/orders` with product 1 qty 1 plus product 2 qty 99999 (see `requests.http`).
2. Response is `409 Conflict`.
3. `GET /api/products/1` still shows the original stock - the order header, the stock update for product 1 and the order line were all rolled back.

## Project layout

```
AdoDataService/
  Controllers/  Products, Catalog, Orders
  Data/         SqlConnectionFactory, DbInitializer, ProductRepository, CatalogReader, OrderRepository
  Models/       Entities, DTOs, domain exception
  Services/     DataCache (+ CacheSettings)
  Program.cs  appsettings.json  requests.http
```
