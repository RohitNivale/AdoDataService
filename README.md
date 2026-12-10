# AdoDataService - ADO.NET Data Service with Caching and Web API

An ASP.NET Core (.NET 8) Web API with a **hand-written ADO.NET data layer** (no Entity Framework, no Dapper), configurable in-memory caching, and **transactional order processing** on SQL Server.

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4) ![SQL Server](https://img.shields.io/badge/SQL%20Server-ADO.NET-CC2927) ![API](https://img.shields.io/badge/REST-Swagger-85EA2D)

## Features

| Requirement | Implementation |
|---|---|
| Parameterized CRUD with `SqlConnection` / `SqlCommand` | `Data/ProductRepository.cs` |
| Disconnected data with `SqlDataAdapter` + `DataSet` | `Data/CatalogReader.cs` (`DataRelation`, `DataTable` + `DataView`) |
| Multi-table transaction with commit / rollback | `Data/OrderRepository.cs` (`Orders`, `OrderItems`, `Products`) |
| REST endpoints returning JSON | `Controllers/` - 9 routes (11 endpoints with verbs) |
| Memory cache with configurable expiration | `Services/DataCache.cs` + `CacheSettings` in `appsettings.json` |

## Architecture

```mermaid
flowchart LR
    C[Client / Swagger] --> API[Controllers]
    API --> CACHE[DataCache<br/>IMemoryCache + TTL]
    API --> R1[ProductRepository<br/>SqlCommand / Reader]
    API --> R2[CatalogReader<br/>SqlDataAdapter / DataSet]
    API --> R3[OrderRepository<br/>SqlTransaction]
    R1 & R2 & R3 --> DB[(SQL Server)]
```

## Quick start

Prerequisites: [.NET 8 SDK](https://dotnet.microsoft.com/download) and SQL Server (LocalDB, Express, Docker or full).

```bash
cd AdoDataService
dotnet restore
dotnet run
```

Swagger UI opens at `http://localhost:5000/swagger`. The database, tables and seed data (3 categories, 7 products) are created automatically on first start.

**Using SQL Server in Docker?**
```bash
docker run -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Your_strong_Passw0rd' -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
```
Then set `ConnectionStrings:DefaultConnection` in `appsettings.json`:
```
Server=localhost,1433;Database=AdoDataServiceDb;User Id=sa;Password=Your_strong_Passw0rd;TrustServerCertificate=True;
```

## Screenshots

> Images live in `docs/`. Capture steps are listed under [How to capture the screenshots](#how-to-capture-the-screenshots).

### 1. Swagger UI - all endpoints
![Swagger UI](docs/01-swagger.png)

### 2. Cached product list - `X-Cache: MISS`, then `HIT`
First call hits the database; the second is served from memory.

| First request (MISS) | Second request (HIT) |
|---|---|
| ![Cache miss](docs/02-cache-miss.png) | ![Cache hit](docs/03-cache-hit.png) |

### 3. Catalog via DataSet / DataRelation
Categories with nested products (`GET /api/catalog`).

![Catalog](docs/04-catalog.png)

### 4. Successful order (transaction committed)
`POST /api/orders` returns `201 Created` with the order and its lines; stock is reduced.

![Order created](docs/05-order-created.png)

### 5. Failed order (transaction rolled back)
Requesting more stock than available returns `409 Conflict` with `"rolledBack": true`, and nothing is saved.

![Rollback](docs/06-order-rollback.png)

### 6. Proof of rollback - stock unchanged
`GET /api/products/1` shows the original stock after the failed order.

![Stock unchanged](docs/07-stock-unchanged.png)

### 7. Database tables (SSMS / Azure Data Studio)
![Database](docs/08-database.png)

## API endpoints

| Method | Route | Notes |
|---|---|---|
| GET | `/api/products?page&pageSize&categoryId` | Connected reader, paged (max 100), cached |
| GET | `/api/products/{id}` | Cached |
| POST | `/api/products` | Create; invalidates cache |
| PUT | `/api/products/{id}` | Update; invalidates cache |
| DELETE | `/api/products/{id}` | Soft delete; invalidates cache |
| GET | `/api/catalog` | DataSet + DataRelation, cached |
| GET | `/api/catalog/sales-summary?from&to` | DataTable + DataView, cached (400 if `to` <= `from`) |
| POST | `/api/orders` | Transaction; `409` + full rollback on insufficient stock |
| GET | `/api/orders/{id}` | Order with lines |

Ready-made calls are in `requests.http` (VS Code REST Client / Visual Studio).

## Caching

- `IMemoryCache` wrapped by `DataCache`; expirations come from `appsettings.json`:
  ```json
  "CacheSettings": {
    "ProductExpirationSeconds": 30,
    "CatalogExpirationSeconds": 60,
    "SalesSummaryExpirationSeconds": 120
  }
  ```
- Cached GETs return an `X-Cache: MISS` / `HIT` header.
- Any write (create, update, delete, place order) evicts all cached entries, so clients never read stale stock or prices.
- A per-key `SemaphoreSlim` prevents cache stampedes (many concurrent misses hitting the database).

## Transaction and rollback demo

1. Place a valid order (`requests.http` -> "Place order - succeeds"): product 1 x2 and product 4 x1.
2. Place the failing order: product 1 x1 plus product 2 x99999. Response:
   ```json
   { "error": "Product 2 does not exist, is inactive, or has insufficient stock.", "rolledBack": true }
   ```
3. `GET /api/products/1` - stock is unchanged, because the order header, the stock update for product 1 and the order line were rolled back together.

## Security and integrity

- Every query uses typed `SqlParameter`s, with no string concatenation of user input.
- Stock is decremented with `UPDATE ... WHERE Stock >= @Qty ... OUTPUT INSERTED.Price`, which is atomic and prevents overselling under concurrency. Order lines are processed in product-id order to reduce deadlock risk.
- Database `CHECK` and `FOREIGN KEY` constraints back up the API's DataAnnotations validation.

## Project structure

```
AdoDataService/
├── Controllers/   ProductsController, CatalogController, OrdersController
├── Data/          SqlConnectionFactory, DbInitializer, ProductRepository,
│                  CatalogReader, OrderRepository
├── Models/        Entities, DTOs, InsufficientStockException
├── Services/      DataCache (+ CacheSettings)
├── docs/          Screenshots used in this README
├── Program.cs     DI, Swagger, startup DB initialisation
├── appsettings.json
└── requests.http
```

## How to capture the screenshots

Save each image in `docs/` with the filename shown in the README.

| File | What to capture |
|---|---|
| `01-swagger.png` | Browser at `/swagger` with all controllers expanded |
| `02-cache-miss.png` | Swagger or REST Client `GET /api/products?page=1&pageSize=5`, showing the `x-cache: MISS` header |
| `03-cache-hit.png` | Same request again within 30 s, showing `x-cache: HIT` |
| `04-catalog.png` | `GET /api/catalog` response body |
| `05-order-created.png` | Successful `POST /api/orders` (201) |
| `06-order-rollback.png` | Failing `POST /api/orders` (409, `rolledBack: true`) |
| `07-stock-unchanged.png` | `GET /api/products/1` after the failed order |
| `08-database.png` | `SELECT * FROM Products` / `Orders` / `OrderItems` in SSMS or Azure Data Studio |

Tip: in Swagger, use "Try it out" -> "Execute" and capture the response code, body and headers together.
