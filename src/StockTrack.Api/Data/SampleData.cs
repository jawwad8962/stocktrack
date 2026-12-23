using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Domain;
using StockTrack.Api.Movements;

namespace StockTrack.Api.Data;

public static class SampleData
{
    /// <summary>Gives a new, empty database a small shop to look at. Does nothing otherwise.</summary>
    public static async Task AddIfEmptyAsync(StockDbContext db, StockService stock)
    {
        if (await db.Products.AnyAsync())
        {
            return;
        }

        var tea = new Product { Name = "Black tea 500 g", Sku = "TEA-500", ReorderLevel = 10 };
        var rice = new Product { Name = "Basmati rice 5 kg", Sku = "RICE-5K", ReorderLevel = 8 };
        var soap = new Product { Name = "Hand soap", Sku = "SOAP-01", ReorderLevel = 15 };

        db.Products.AddRange(tea, rice, soap);
        await db.SaveChangesAsync();

        // Stock goes in as movements, like real use, so the history explains every quantity.
        await stock.RecordAsync(tea.Id, MovementType.In, 40, "Opening stock");
        await stock.RecordAsync(tea.Id, MovementType.Out, 6, "Counter sale");
        await stock.RecordAsync(rice.Id, MovementType.In, 20, "Opening stock");
        await stock.RecordAsync(rice.Id, MovementType.Out, 12, "Restaurant order");
        await stock.RecordAsync(soap.Id, MovementType.In, 5, "Opening stock");
    }
}
