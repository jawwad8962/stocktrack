using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Auth;
using StockTrack.Api.Data;
using StockTrack.Api.Domain;
using StockTrack.Api.Errors;

namespace StockTrack.Api.Movements;

public static class MovementEndpoints
{
    public static void MapMovementEndpoints(this IEndpointRouteBuilder app)
    {
        var movements = app.MapGroup("/products/{id:int}/movements")
            .WithTags("Stock movements")
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        movements.MapPost("/", RecordMovement)
            .WithSummary("Record stock in or out")
            .RequireAuthorization(AuthSetup.CanEdit)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        movements.MapGet("/", ListMovements)
            .WithSummary("Show a product's stock history, newest first")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Created<RecordMovementResponse>, ProblemHttpResult>> RecordMovement(
        int id,
        RecordMovementRequest request,
        StockService stock,
        CancellationToken cancellationToken)
    {
        // Validation has already refused a request without a type.
        var type = request.Type!.Value;
        var result = await stock.RecordAsync(id, type, request.Quantity, request.Note, cancellationToken);

        return result switch
        {
            RecordMovementResult.Recorded recorded => TypedResults.Created(
                $"/products/{id}/movements",
                new RecordMovementResponse(MovementResponse.From(recorded.Movement), recorded.QuantityOnHand)),
            RecordMovementResult.ProductNotFound => Problems.ProductNotFound(id),
            RecordMovementResult.NotEnoughStock refused => Problems.NotEnoughStock(request.Quantity, refused.Available),
            RecordMovementResult.TooMuchStock refused => Problems.TooMuchStock(request.Quantity, refused.Available),
            _ => throw new InvalidOperationException($"Unhandled result {result.GetType().Name}.")
        };
    }

    private static async Task<Results<Ok<List<MovementResponse>>, ProblemHttpResult>> ListMovements(
        int id,
        StockDbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.Products.AnyAsync(p => p.Id == id, cancellationToken))
        {
            return Problems.ProductNotFound(id);
        }

        var movements = await db.StockMovements
            .AsNoTracking()
            .Where(m => m.ProductId == id)
            .OrderByDescending(m => m.Id)
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(movements.Select(MovementResponse.From).ToList());
    }
}
