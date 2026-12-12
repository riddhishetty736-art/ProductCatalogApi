# Product Catalog API – ADO.NET Data Service with Caching

A small ASP.NET Core Web API (.NET 8) that exposes a product catalog and order system
through a hand-written ADO.NET data access layer, with in-memory caching.

## Requirements
- .NET 8 SDK
- SQL Server LocalDB (installed with Visual Studio) **or** any SQL Server instance

## How to run
1. Open the folder in Visual Studio / VS Code.
2. (Optional) change `ConnectionStrings:DefaultConnection` in `appsettings.json` if you are not using LocalDB.
3. Run:
   ```
   dotnet run
   ```
4. Open http://localhost:5080 – it redirects to the Swagger UI where every endpoint can be tried.

The database `ProductCatalogDb`, its tables and sample data are created automatically on first start
(`Data/DbInitializer.cs` + `Sql/schema.sql`).

## Project structure
```
Controllers/   ProductsController, OrdersController, ReportsController
Data/          ProductRepository, OrderRepository, DbInitializer (all ADO.NET code)
Services/      ProductService (caching layer), CacheResult
Models/        Entities, request models, report models, OrderException
Options/       CacheSettings (bound to appsettings.json)
Sql/           schema.sql
```

## Requirement checklist
| Requirement | Where |
|---|---|
| CRUD with `SqlConnection` / `SqlCommand`, parameterized | `Data/ProductRepository.cs` (`GetAll`, `GetById`, `Create`, `Update`, `Delete`) |
| Disconnected retrieval with `SqlDataAdapter` + `DataSet` | `ProductRepository.GetInventoryReport` |
| Transaction over multiple tables, commit + rollback | `Data/OrderRepository.PlaceOrderAsync` (Products, Orders, OrderItems) |
| At least three REST endpoints returning JSON | 8 endpoints, listed below |
| Memory cache with configurable expiration | `Services/ProductService.cs` + `Cache` section in `appsettings.json` |

## Endpoints
| Method | URL | Description |
|---|---|---|
| GET | `/api/products?category=` | List products (cached) |
| GET | `/api/products/{id}` | Get one product (cached) |
| POST | `/api/products` | Create product |
| PUT | `/api/products/{id}` | Update product |
| DELETE | `/api/products/{id}` | Delete product (409 if used in an order) |
| POST | `/api/orders` | Place order (transaction) |
| GET | `/api/orders/{id}` | Get order with items |
| GET | `/api/reports/inventory?threshold=10` | Inventory report (DataSet, cached) |

## Caching
- Uses `IMemoryCache`. Lifetimes are set in `appsettings.json`:
  ```json
  "Cache": { "ProductCacheMinutes": 5, "ReportCacheMinutes": 10 }
  ```
- Every cached response carries an `X-Cache: HIT` or `MISS` header, so you can see it working.
- Create / update / delete / place-order clear the cache, so data is never stale after a change.

## How to demonstrate it
1. `GET /api/products` → `X-Cache: MISS`; call again → `X-Cache: HIT`.
2. `POST /api/orders` with an item that has too little stock → 400 error. Check `GET /api/products`:
   stock of the other items in that order is unchanged (rollback worked).
3. `POST /api/orders` with valid items → 201; stock decreases and the product list shows MISS again (cache invalidated).
4. `GET /api/reports/inventory` shows the DataSet-based report.

## SQL injection safety
No SQL is built by concatenating user input. Every value goes through `SqlParameter` with an explicit type.
