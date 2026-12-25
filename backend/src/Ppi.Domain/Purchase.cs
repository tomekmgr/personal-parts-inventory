namespace Ppi.Domain;

/// <summary>
/// Pieces that were added to the stock, and what was paid for them.
/// Created by its <see cref="Part"/>, which also updates the average cost.
/// </summary>
public sealed class Purchase
{
    // For EF Core.
    private Purchase() { }

    public Guid Id { get; private set; }
    public Guid PartId { get; private set; }
    public int Quantity { get; private set; }

    /// <summary>The price of one piece.</summary>
    public decimal UnitPrice { get; private set; }
    public string Currency { get; private set; } = null!;
    public DateTimeOffset AddedAt { get; private set; }

    internal static Purchase Create(Guid partId, int quantity, Price price, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            PartId = partId,
            Quantity = quantity,
            UnitPrice = price.Amount,
            Currency = price.Currency,
            AddedAt = now,
        };
}
