namespace StockTrack.Api.Domain;

public enum MovementType
{
    In,
    Out
}

/// <summary>One change to a product's stock. Movements are only ever added, never edited.</summary>
public class StockMovement
{
    public const int MaxNoteLength = 500;

    public int Id { get; init; }

    public required int ProductId { get; init; }

    public required MovementType Type { get; init; }

    public required int Quantity { get; init; }

    public string? Note { get; init; }

    public required DateTime CreatedAt { get; init; }
}
