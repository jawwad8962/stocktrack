using System.ComponentModel.DataAnnotations;
using StockTrack.Api.Domain;

namespace StockTrack.Api.Movements;

// Type is nullable so that leaving it out is an error, not silently the first value, "In".
public record RecordMovementRequest(
    [Required] MovementType? Type,
    [Range(1, RecordMovementRequest.MaxQuantity)] int Quantity,
    [MaxLength(StockMovement.MaxNoteLength)] string? Note)
{
    public const int MaxQuantity = 1_000_000;
}

public record MovementResponse(int Id, MovementType Type, int Quantity, string? Note, DateTime CreatedAt)
{
    public static MovementResponse From(StockMovement movement) =>
        new(movement.Id, movement.Type, movement.Quantity, movement.Note, movement.CreatedAt);
}

public record RecordMovementResponse(MovementResponse Movement, int QuantityOnHand);
