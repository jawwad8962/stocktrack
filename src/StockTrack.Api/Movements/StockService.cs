using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Data;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Movements;

public abstract record RecordMovementResult
{
    public sealed record Recorded(StockMovement Movement, int QuantityOnHand) : RecordMovementResult;

    public sealed record ProductNotFound : RecordMovementResult;

    public sealed record NotEnoughStock(int Available) : RecordMovementResult;

    public sealed record TooMuchStock(int Available) : RecordMovementResult;
}

/// <summary>The only place that changes a product's quantity.</summary>
public class StockService(StockDbContext db, TimeProvider clock)
{
    public async Task<RecordMovementResult> RecordAsync(
        int productId,
        MovementType type,
        int quantity,
        string? note,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        var change = type == MovementType.In ? quantity : -quantity;

        // The new quantity and the movement are saved together or not at all.
        // Leaving this method without a commit rolls both back.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Check and change in one UPDATE. Reading the quantity first and saving it afterwards
        // would let two sales both see the last item and both sell it.
        var updated = await db.Products
            .Where(p => p.Id == productId
                && p.Quantity + change >= 0
                && p.Quantity + change <= Product.MaxQuantity)
            .ExecuteUpdateAsync(
                set => set.SetProperty(p => p.Quantity, p => p.Quantity + change),
                cancellationToken);

        var onHand = await db.Products
            .Where(p => p.Id == productId)
            .Select(p => (int?)p.Quantity)
            .SingleOrDefaultAsync(cancellationToken);

        if (onHand is null)
        {
            return new RecordMovementResult.ProductNotFound();
        }

        if (updated == 0)
        {
            return type == MovementType.Out
                ? new RecordMovementResult.NotEnoughStock(onHand.Value)
                : new RecordMovementResult.TooMuchStock(onHand.Value);
        }

        var movement = new StockMovement
        {
            ProductId = productId,
            Type = type,
            Quantity = quantity,
            Note = note,
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };

        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RecordMovementResult.Recorded(movement, onHand.Value);
    }
}
