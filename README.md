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

Open <http://localhost:5041> to see and call every endpoint. The first run creates the database and
adds three sample products. To start again, stop the API and delete the `stocktrack.db*` files in
`src/StockTrack.Api`.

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
