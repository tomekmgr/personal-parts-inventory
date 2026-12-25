using ErrorOr;

namespace Ppi.Domain;

/// <summary>A labelled bag whose contents were added to the stock. Kept to notice when it is scanned again.</summary>
public sealed class ReceivedBag
{
    // For EF Core.
    private ReceivedBag() { }

    public Guid Id { get; private set; }
    public Guid PartId { get; private set; }

    /// <summary>
    /// The vendor's order and line, such as "12345678/3". Null if the label doesn't say.
    /// Several bags can have the same one, when a vendor splits a line.
    /// </summary>
    public string? OrderNumber { get; private set; }

    /// <summary>The vendor's own symbol for the part.</summary>
    public string Sku { get; private set; } = null!;
    public int Quantity { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>
    /// Adds the bag's pieces to the part's stock and puts the part at the location,
    /// or changes nothing and returns every rule that the values break.
    /// </summary>
    /// <param name="unitPrice">What one piece cost, or null if the user doesn't know.</param>
    public static ErrorOr<ReceivedBag> Create(
        Part part,
        string? sku,
        string? orderNumber,
        int? quantity,
        string? location,
        DateTimeOffset now,
        decimal? unitPrice = null,
        string? currency = null
    )
    {
        var cleanSku = Text.Clean(sku);
        var cleanOrder = Text.Clean(orderNumber);

        List<Error> errors = [];
        if (cleanSku is null)
        {
            errors.Add(ReceivedBagErrors.SkuRequired);
        }

        Text.CheckLength(errors, cleanSku, PartLimits.ShortText, "ReceivedBag.Sku", "SKU");
        Text.CheckLength(
            errors,
            cleanOrder,
            PartLimits.ShortText,
            "ReceivedBag.OrderNumber",
            "order number"
        );
        if (errors.Count > 0)
        {
            return errors;
        }

        var received = part.Receive(quantity, location, unitPrice, currency, now);
        return received.IsError
            ? received.Errors
            : new ReceivedBag
            {
                Id = Guid.CreateVersion7(),
                PartId = part.Id,
                OrderNumber = cleanOrder,
                Sku = cleanSku!,
                Quantity = quantity!.Value,
                ReceivedAt = now,
            };
    }
}
