using ErrorOr;

namespace Ppi.Domain;

public static class ReceivedBagErrors
{
    public static Error SkuRequired { get; } =
        Error.Validation("ReceivedBag.SkuRequired", "The label has no part number.");

    public static Error QuantityRequired { get; } =
        Error.Validation("ReceivedBag.QuantityRequired", "Enter how many pieces to add.");

    public static Error InvoiceRequired { get; } =
        Error.Validation(
            "ReceivedBag.InvoiceRequired",
            "The invoice number or the item number is missing."
        );

    public static Error TooMany { get; } =
        Error.Validation("ReceivedBag.TooMany", "That is more than the stock can hold.");
}
