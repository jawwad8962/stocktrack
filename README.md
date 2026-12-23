# StockTrack

[![CI](https://github.com/jawwad8962/stocktrack/actions/workflows/ci.yml/badge.svg)](https://github.com/jawwad8962/stocktrack/actions/workflows/ci.yml)

StockTrack is a small ASP.NET Core API that tells a shop what is in stock, what came in, what went
out and what is running low. Stock never changes by editing a number: every change is recorded as a
movement, and a sale that would take stock below zero is refused.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). There is no database
to install.

```
git clone https://github.com/jawwad8962/stocktrack.git
cd stocktrack
dotnet run --project src/StockTrack.Api
```

Open <http://localhost:5041> to see and call every endpoint. Press Ctrl+C to stop.

On the first run the API creates the database and adds three sample products with some history, so
there is something to look at straight away.

## Database

The database is a single SQLite file, `src/StockTrack.Api/stocktrack.db`. The two files that may
appear next to it, `stocktrack.db-shm` and `stocktrack.db-wal`, belong to SQLite. Git ignores all three.

- **Tables:** `Products` holds each product and its current quantity. `StockMovements` holds every
  change, linked to its product.
- **Creating and updating it:** the API applies any missing migrations each time it starts, so there
  is no separate database command to run.
- **Starting again:** stop the API, delete the `stocktrack.db*` files, and run it again.
- **Looking inside:** open the file with any SQLite viewer, such as DB Browser for SQLite.
- **Changing the tables:** edit the classes in `Domain`, then create a migration:

  ```
  dotnet tool restore
  dotnet ef migrations add DescribeTheChange --project src/StockTrack.Api -o Data/Migrations
  ```

## Settings

Settings are in `src/StockTrack.Api/appsettings.json`. `appsettings.Development.json` overrides them
in development, which is what `dotnet run` uses. There are no passwords or keys to set.

| Setting | Default | What it does |
| --- | --- | --- |
| `ConnectionStrings:StockTrack` | `Data Source=stocktrack.db` | Where the SQLite file is. A relative path starts at `src/StockTrack.Api` under `dotnet run`. The folder must already exist. |
| `SampleData` | `false`, or `true` in development | Adds the sample shop when there are no products. |
| `Logging:LogLevel` | `Information`, or `Warning` for ASP.NET Core and EF Core | How much is logged. Set `Microsoft.EntityFrameworkCore` to `Information` to see the SQL. |
| `AllowedHosts` | `*` | Which host names the API answers to. |

The address, <http://localhost:5041>, is set in `src/StockTrack.Api/Properties/launchSettings.json`.

Any setting can also come from an environment variable, with `__` in place of `:`. In PowerShell:

```powershell
$env:ConnectionStrings__StockTrack = "Data Source=C:/data/shop.db"
dotnet run --project src/StockTrack.Api
```

Outside development the API starts with an empty database and does not serve the documentation page.

## Sample data

In development, an empty database is filled with this small shop:

| Id | Product | SKU | Reorder level | Movements added | In stock | Low stock? |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Black tea 500 g | `TEA-500` | 10 | 40 in, 6 out | 34 | No |
| 2 | Basmati rice 5 kg | `RICE-5K` | 8 | 20 in, 12 out | 8 | Yes, exactly at its level |
| 3 | Hand soap | `SOAP-01` | 15 | 5 in | 5 | Yes |

- **Turn it off or on:** set `SampleData` to `false` or `true` in the settings above.
- **Add your own:** in [`SampleData.cs`](src/StockTrack.Api/Data/SampleData.cs), add a product to the
  list and record its opening stock as a movement:

  ```csharp
  var sugar = new Product { Name = "Sugar 1 kg", Sku = "SUGAR-1K", ReorderLevel = 12 };
  db.Products.AddRange(tea, rice, soap, sugar);
  await db.SaveChangesAsync();

  await stock.RecordAsync(sugar.Id, MovementType.In, 30, "Opening stock");
  ```

  Then delete the `stocktrack.db*` files and run again, because sample data is only added when there
  are no products.

## Try it

Sell 4 packs of tea (in PowerShell, use the page above instead of `curl`):

```bash
curl -X POST http://localhost:5041/products/1/movements \
  -H "Content-Type: application/json" \
  -d '{ "type": "Out", "quantity": 4, "note": "Counter sale" }'
```

```json
{
  "movement": {
    "id": 6,
    "type": "Out",
    "quantity": 4,
    "note": "Counter sale",
    "createdAt": "2026-12-23T20:01:30.5724383Z"
  },
  "quantityOnHand": 30
}
```

Now try to sell 500. The API answers `409 Conflict`, and the stock stays at 30:

```json
{
  "title": "Not enough stock",
  "status": 409,
  "detail": "Cannot take out 500. Only 30 in stock."
}
```

## Endpoints

| Method and path | What it does |
| --- | --- |
| `POST /products` | Add a product |
| `GET /products` | List products |
| `GET /products/{id}` | Show one product |
| `PUT /products/{id}` | Change the name or reorder level, not the quantity |
| `POST /products/{id}/movements` | Record stock in or out |
| `GET /products/{id}/movements` | Show the history, newest first |
| `GET /products/low-stock` | List products at or below their reorder level |

Bad input returns `400`, a missing product `404`, and a duplicate SKU or too little stock `409`.
Errors use the standard problem details format.

## Run the tests

```
dotnet test
```

The tests call the API over HTTP, and each one gets its own temporary SQLite database. That way they
check the routing, validation and SQL together, with nothing mocked.

## Decisions

**Stock changes are movements.** A plain quantity can say there are 30 packs, but not why. With
movements, the shop can trace every number. The product also stores its current quantity, so reading
it does not mean adding up the whole history. Both are saved in one transaction.

**Two sales at the same moment cannot oversell.** This was the hard part. Reading the quantity,
checking it and then saving looks correct, but two requests can both read the last item before
either saves. Instead, [`StockService`](src/StockTrack.Api/Movements/StockService.cs) checks and
changes the stock in a single `UPDATE`:

```sql
UPDATE Products SET Quantity = Quantity - 1 WHERE Id = 1 AND Quantity - 1 >= 0
```

If no row changes, the sale is refused. One test sends 30 sales at once for 10 items and expects
exactly 10 to succeed. Against a read-then-save version that test fails: all 30 go through.

**SQLite.** You can run the project without setting up a server. The cost is that SQLite allows one
write at a time, which is fine for one shop but not for many.

**The database has rules too.** A unique index on SKU and a check that quantity is never negative
still hold if the code has a bug.

## What I would improve next

1. **Login**, and recording who made each movement.
2. **Safe retries.** If a till loses its connection and sends the same sale again, it is counted
   twice. An idempotency key would fix that.
3. **Paging** for the product list and history.
4. **PostgreSQL** for more than one shop. The single `UPDATE` works there too, but the duplicate SKU
   check reads a SQLite error code and would need changing.

A frontend, multiple warehouses and hosting are left out of this version on purpose.
