using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Auth;
using StockTrack.Api.Data;
using StockTrack.Api.Domain;
using StockTrack.Api.Errors;

namespace StockTrack.Api.Products;

public static class ProductEndpoints
{
    private const int SqliteUniqueConstraintViolation = 2067;

    public static void MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var products = app.MapGroup("/products")
            .WithTags("Products")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        products.MapPost("/", CreateProduct)
            .WithSummary("Add a product")
            .RequireAuthorization(AuthSetup.CanEdit)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        products.MapGet("/", ListProducts)
            .WithSummary("List products");

        products.MapGet("/low-stock", ListLowStock)
            .WithSummary("List products at or below their reorder level");

        products.MapGet("/{id:int}", GetProduct)
            .WithSummary("Show one product")
            .ProducesProblem(StatusCodes.Status404NotFound);

        products.MapPut("/{id:int}", UpdateProduct)
            .WithSummary("Change a product's name or reorder level")
            .RequireAuthorization(AuthSetup.CanEdit)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Created<ProductResponse>, ProblemHttpResult>> CreateProduct(
        CreateProductRequest request,
        StockDbContext db,
        CancellationToken cancellationToken)
    {
        // Validation has already refused a request without a name or SKU.
        var product = new Product
        {
            Name = request.Name!.Trim(),
            Sku = Product.NormalizeSku(request.Sku!),
            ReorderLevel = request.ReorderLevel
        };

        if (await db.Products.AnyAsync(p => p.Sku == product.Sku, cancellationToken))
        {
            return Problems.DuplicateSku(product.Sku);
        }

        db.Products.Add(product);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateSku(exception))
        {
            // Another request added the same SKU after the check above. The unique index caught it.
            return Problems.DuplicateSku(product.Sku);
        }

        return TypedResults.Created($"/products/{product.Id}", ProductResponse.From(product));
    }

    private static async Task<Ok<List<ProductResponse>>> ListProducts(
        StockDbContext db,
        CancellationToken cancellationToken)
    {
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(cancellationToken);

        return TypedResults.Ok(products.Select(ProductResponse.From).ToList());
    }

    private static async Task<Ok<List<ProductResponse>>> ListLowStock(
        StockDbContext db,
        CancellationToken cancellationToken)
    {
        var products = await db.Products
            .AsNoTracking()
            .Where(p => p.Quantity <= p.ReorderLevel)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(products.Select(ProductResponse.From).ToList());
    }

    private static async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> GetProduct(
        int id,
        StockDbContext db,
        CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

        return product is null
            ? Problems.ProductNotFound(id)
            : TypedResults.Ok(ProductResponse.From(product));
    }

    private static async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> UpdateProduct(
        int id,
        UpdateProductRequest request,
        StockDbContext db,
        CancellationToken cancellationToken)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (product is null)
        {
            return Problems.ProductNotFound(id);
        }

        // EF Core writes only the columns that changed, so this cannot undo a sale made meanwhile.
        product.Name = request.Name!.Trim();
        product.ReorderLevel = request.ReorderLevel!.Value;
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(ProductResponse.From(product));
    }

    private static bool IsDuplicateSku(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueConstraintViolation };
}
