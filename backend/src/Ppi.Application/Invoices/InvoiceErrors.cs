using ErrorOr;

namespace Ppi.Application.Invoices;

public static class InvoiceErrors
{
    public const int MaxItems = 1000;

    public static Error NothingToImport { get; } =
        Error.Validation("Invoice.Nothing", "Choose at least one item.");

    public static Error TooMany { get; } =
        Error.Validation(
            "Invoice.TooMany",
            $"The file has more than {MaxItems} items. Export fewer invoices at a time."
        );

    public static Error SkuRequired { get; } =
        Error.Validation("Invoice.SkuRequired", "An item has no vendor's part number.");

    public static Error AlreadyAdded(string line) =>
        Error.Conflict(
            "Invoice.AlreadyAdded",
            $"Item {line} was already added to your stock. Open the file again to see what is left."
        );
}
