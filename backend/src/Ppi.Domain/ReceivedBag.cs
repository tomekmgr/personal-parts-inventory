using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Pieces that a vendor sent and that were added to the stock, from a bag's label or from an invoice.
/// Kept to notice when the same pieces are about to be added again.
/// </summary>
public sealed class ReceivedBag
{
    // For EF Core.
    private ReceivedBag() { }

    public Guid Id { get; private set; }
    public Guid PartId { get; private set; }

    /// <summary>
    /// The vendor's order and line, such as "12345678/3". Null if the label doesn't say.
    /// Several bags can have the same one, when a vendor splits a line. An invoice only has the order,
    /// such as "12345678".
    /// </summary>
    public string? OrderNumber { get; private set; }

    /// <summary>
    /// The invoice and the item on it, such as "1234567890/3". Null for a bag that was scanned.
    /// </summary>
    public string? InvoiceLine { get; private set; }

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
    ) => Create(part, sku, orderNumber, quantity, location, unitPrice, currency, null, now);

    private static ErrorOr<ReceivedBag> Create(
        Part part,
        string? sku,
        string? orderNumber,
        int? quantity,
        string? location,
        decimal? unitPrice,
        string? currency,
        PurchaseOrigin? origin,
        DateTimeOffset now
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

        var received = part.Receive(quantity, location, unitPrice, currency, now, origin);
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
                InvoiceLine = origin?.InvoiceLine,
            };
    }

    /// <summary>
    /// Adds the pieces of one item on an invoice to the part's stock, or changes nothing and returns
    /// every rule that the values break. Without a location, the part stays where it is.
    /// </summary>
    /// <param name="orderNumber">The order without its line, such as "12345678".</param>
    /// <param name="unitPrice">What one piece cost, or null to estimate it.</param>
    /// <param name="issuedOn">The date of the invoice. Null for today.</param>
    /// <param name="paidQuantity">How many pieces were paid for, if some were used already. Null for all.</param>
    public static ErrorOr<ReceivedBag> CreateFromInvoice(
        Part part,
        string? invoiceNumber,
        string? itemNumber,
        string? sku,
        string? orderNumber,
        int? quantity,
        string? location,
        DateTimeOffset now,
        decimal? unitPrice = null,
        string? currency = null,
        DateOnly? issuedOn = null,
        int? paidQuantity = null
    )
    {
        if (InvoiceLineOf(invoiceNumber, itemNumber) is not { } line)
        {
            return ReceivedBagErrors.InvoiceRequired;
        }

        List<Error> errors = [];
        CheckInvoiceLine(errors, line);
        if (errors.Count > 0)
        {
            return errors;
        }

        return Create(
            part,
            sku,
            orderNumber,
            quantity,
            Text.Clean(location) ?? part.Location,
            unitPrice,
            currency,
            new(issuedOn, paidQuantity, line),
            now
        );
    }

    internal static void CheckInvoiceLine(List<Error> errors, string line) =>
        Text.CheckLength(
            errors,
            line,
            PartLimits.ShortText,
            "ReceivedBag.InvoiceLine",
            "invoice number"
        );

    /// <summary>What <see cref="InvoiceLine"/> holds for an item. Null if a number is missing.</summary>
    public static string? InvoiceLineOf(string? invoiceNumber, string? itemNumber) =>
        Text.Clean(invoiceNumber) is { } invoice && Text.Clean(itemNumber) is { } item
            ? $"{invoice}/{item}"
            : null;
}
