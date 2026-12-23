# StockTrack

[![CI](https://github.com/jawwad8962/stocktrack/actions/workflows/ci.yml/badge.svg)](https://github.com/jawwad8962/stocktrack/actions/workflows/ci.yml)

StockTrack is a small ASP.NET Core API that tells a shop what is in stock, what came in, what went
out and what is running low. Stock never changes by editing a number: every change is recorded as a
movement, and a sale that would take stock below zero is refused. Users sign in, and their role decides
whether they can change stock or only look at it.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). There is no database
to install.

```
git clone https://github.com/jawwad8962/stocktrack.git
cd stocktrack
dotnet run --project src/StockTrack.Api
```

Open <http://localhost:5041> to see and call every endpoint. Press Ctrl+C to stop.

Two demo users exist in development only:

| Username | Password | Role | Can do |
| --- | --- | --- | --- |
| `editor` | `editor-demo-only` | Editor | Read, add and update products, record stock |
| `viewer` | `viewer-demo-only` | Viewer | Read only |

On the page, call `POST /auth/login`, copy the `accessToken`, click **Authorize** and paste it.

On the first run the API creates the database and adds three sample products with some history, so
there is something to look at straight away.

## Database

The database is a single SQLite file, `src/StockTrack.Api/stocktrack.db`. The two files that may
appear next to it, `stocktrack.db-shm` and `stocktrack.db-wal`, belong to SQLite. Git ignores all three.

- **Tables:** `Products` holds each product and its current quantity. `StockMovements` holds every
  change, linked to its product. `Users` holds usernames, roles and password hashes, never passwords.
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
in development, which is what `dotnet run` uses. You do not need to change any
to run it locally.

| Setting | Default | What it does |
| --- | --- | --- |
| `ConnectionStrings:StockTrack` | `Data Source=stocktrack.db` | Where the SQLite file is. A relative path starts at `src/StockTrack.Api` under `dotnet run`. The folder must already exist. |
| `SampleData` | `false`, or `true` in development | Adds the sample shop when there are no products. |
| `Logging:LogLevel` | `Information`, or `Warning` for ASP.NET Core and EF Core | How much is logged. Set `Microsoft.EntityFrameworkCore` to `Information` to see the SQL. |
| `AllowedHosts` | `localhost;127.0.0.1;[::1]` | The host names the API answers to, separated by `;`. Any other gets `400`. |
| `Cors:AllowedOrigins` | None, or `http://localhost:4200` in development | The websites whose pages may call the API from a browser. |
| `Jwt:Key` | Empty | Signs the access tokens. In development an empty key means a random one on each start, so sign in again after a restart. Anywhere else the API does not start without one. |
| `Jwt:Issuer`, `Jwt:Audience` | `StockTrack` | Written into each token and checked on each request. |
| `Jwt:LifetimeMinutes` | `60` | How long a token works. |
| `LoginAttemptsPerMinute` | `10` | Sign-in attempts allowed per minute from one address. |
| `Users` | None, or the two demo users in development | Users to add at startup if they do not exist yet. Each has a `Username`, a `Password` of at least 12 characters and a `Role`. |

The address, <http://localhost:5041>, is set in `src/StockTrack.Api/Properties/launchSettings.json`.

Any setting can also come from an environment variable, with `__` in place of `:`.

### Running it in public

Keep the signing key and passwords in environment variables or a secret store, never in a file in
the repo. This is the least you need to set, in PowerShell:

```powershell
$env:Jwt__Key = "<a random secret of at least 32 characters>"
$env:AllowedHosts = "api.yourshop.com"
$env:Cors__AllowedOrigins__0 = "https://yourshop.com"
$env:Users__0__Username = "owner"
$env:Users__0__Password = "<a strong password>"
$env:Users__0__Role = "Editor"
dotnet run --no-launch-profile --project src/StockTrack.Api
```

Without the launch profile the API runs in production mode: no demo users, no sample data and no
documentation page. Serve it over HTTPS. Behind a proxy that handles HTTPS, also set
`ASPNETCORE_FORWARDEDHEADERS_ENABLED` to `true`, so the API sees the real scheme and caller address.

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

Sign in, then sell 4 packs of tea (in PowerShell, use the page above instead of `curl`):

```bash
TOKEN=$(curl -s http://localhost:5041/auth/login \
  -H "Content-Type: application/json" \
  -d '{ "username": "editor", "password": "editor-demo-only" }' \
  | sed -E 's/.*"accessToken":"([^"]+)".*/\1/')

curl http://localhost:5041/products/1/movements \
  -H "Authorization: Bearer $TOKEN" \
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

| Method and path | What it does | Who can call it |
| --- | --- | --- |
| `POST /auth/login` | Sign in and get an access token | Anyone |
| `GET /products` | List products | Viewer, Editor |
| `GET /products/{id}` | Show one product | Viewer, Editor |
| `GET /products/low-stock` | List products at or below their reorder level | Viewer, Editor |
| `GET /products/{id}/movements` | Show the history, newest first | Viewer, Editor |
| `POST /products` | Add a product | Editor |
| `PUT /products/{id}` | Change the name or reorder level, not the quantity | Editor |
| `POST /products/{id}/movements` | Record stock in or out | Editor |

Bad input returns `400`, a missing or invalid token `401`, a viewer trying to change something `403`,
a missing product `404`, a duplicate SKU or too little stock `409`, and too many sign-ins `429`.
Errors use the standard problem details format.

## Security

- **Access tokens (JWT).** Every endpoint except sign-in needs one. The signature, issuer, audience and
  expiry are checked on each request. An endpoint with no access rule still needs a signed-in user, so
  a new one cannot be left open by mistake.
- **Passwords** are saved as salted hashes. A wrong username and a wrong password get the same answer,
  and sign-in attempts are limited.
- **Hosts and origins** are both short lists of what is allowed. `AllowedHosts` checks the address a
  request was sent to. The origin list tells browsers which websites may read the answers. It does not
  stop other programs from calling the API, which is the job of the token.
- **Response headers** stop browsers from guessing content types, framing the API, loading anything from
  it or caching stock data. Outside development, HTTPS responses also tell browsers to keep using HTTPS.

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

1. **Record who made each movement**, now that users sign in.
2. **Safe retries.** If a till loses its connection and sends the same sale again, it is counted
   twice. An idempotency key would fix that.
3. **Managing users in the API.** Today they come from settings, and a removed user's token keeps working
   until it expires.
4. **Paging** for the product list and history.
5. **PostgreSQL** for more than one shop. The single `UPDATE` works there too, but the duplicate SKU
   check reads a SQLite error code and would need changing.

A frontend, multiple warehouses and hosting are left out of this version on purpose.
