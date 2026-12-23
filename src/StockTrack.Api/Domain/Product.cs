namespace StockTrack.Api.Domain;

public class Product
{
    public const int MaxNameLength = 200;
    public const int MaxSkuLength = 50;
    public const int MaxQuantity = 1_000_000_000;

    public int Id { get; init; }

    public required string Name { get; set; }

    public required string Sku { get; init; }

    /// <summary>
    /// What is on the shelf now. Only <see cref="Movements.StockService"/> changes it, together
    /// with the <see cref="StockMovement"/> that explains the change.
    /// </summary>
    public int Quantity { get; private set; }

    public int ReorderLevel { get; set; }

    /// <summary>Shops type the same code as "tea-01" and "TEA-01 ", so both are stored alike.</summary>
    public static string NormalizeSku(string sku) => sku.Trim().ToUpperInvariant();
}
