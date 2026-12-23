using System.ComponentModel.DataAnnotations;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Products;

// Neither request has a quantity. Stock only changes through a movement.
public record CreateProductRequest(
    [Required, MaxLength(Product.MaxNameLength)] string? Name,
    [Required, MaxLength(Product.MaxSkuLength)] string? Sku,
    [Range(0, Product.MaxQuantity)] int ReorderLevel = 0);

// ReorderLevel is nullable so that leaving it out is an error, not a silent reset to 0.
public record UpdateProductRequest(
    [Required, MaxLength(Product.MaxNameLength)] string? Name,
    [Required, Range(0, Product.MaxQuantity)] int? ReorderLevel);

public record ProductResponse(int Id, string Name, string Sku, int Quantity, int ReorderLevel)
{
    public static ProductResponse From(Product product) =>
        new(product.Id, product.Name, product.Sku, product.Quantity, product.ReorderLevel);
}
