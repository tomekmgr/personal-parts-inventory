using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Pieces that were added to the stock, and what was paid for them.
/// Created by its <see cref="Part"/>, which also updates the average cost.
/// It stays when the part is deleted, because the money is spent.
/// </summary>
public sealed class Purchase
{
    // For EF Core.
    private Purchase() { }

    public Guid Id { get; private set; }

    /// <summary>Null after the part was deleted.</summary>
    public Guid? PartId { get; private set; }

    /// <summary>What the part was called when it was bought.</summary>
    public string PartName { get; private set; } = null!;

    /// <summary>How many pieces were added to the stock.</summary>
    public int Quantity { get; private set; }

    /// <summary>How many pieces were paid for. More than were added if some were used before that.</summary>
    public int PaidQuantity { get; private set; }

    /// <summary>The price of one piece.</summary>
    public decimal UnitPrice { get; private set; }
    public string Currency { get; private set; } = null!;

    /// <summary>The day on which the money was spent.</summary>
    public DateOnly BoughtOn { get; private set; }

    /// <summary>When the pieces were added to the stock.</summary>
    public DateTimeOffset AddedAt { get; private set; }

    /// <summary>The invoice and the item on it, such as "1234567890/3". Null if it isn't from an invoice.</summary>
    public string? InvoiceLine { get; private set; }

    internal static Purchase Create(
        Part part,
        int quantity,
        Price price,
        PurchaseOrigin? origin,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            PartId = part.Id,
            PartName = part.Name,
            Quantity = quantity,
            PaidQuantity = Math.Max(quantity, origin?.PaidQuantity ?? quantity),
            UnitPrice = price.Amount,
            Currency = price.Currency,
            BoughtOn = origin?.BoughtOn ?? SpendingDate.Today(now),
            AddedAt = now,
            InvoiceLine = origin?.InvoiceLine,
        };

    /// <summary>Corrects the day on which the money was spent.</summary>
    public ErrorOr<Updated> ChangeDate(DateOnly? boughtOn, DateTimeOffset now)
    {
        List<Error> errors = [];
        SpendingDate.Check(errors, boughtOn, now);
        if (errors.Count > 0)
        {
            return errors;
        }

        BoughtOn = boughtOn!.Value;
        return Result.Updated;
    }
}

/// <summary>What is known about a purchase besides the pieces and their price.</summary>
/// <param name="BoughtOn">The day on which the money was spent. Null for today.</param>
/// <param name="PaidQuantity">How many pieces were paid for, if some were used before the rest was added.</param>
internal sealed record PurchaseOrigin(
    DateOnly? BoughtOn,
    int? PaidQuantity = null,
    string? InvoiceLine = null
);
