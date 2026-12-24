using ErrorOr;

namespace Ppi.Domain;

public static class PartErrors
{
    public static Error NameRequired { get; } =
        Error.Validation("Part.NameRequired", "Enter a name.");

    public static Error NotFound { get; } =
        Error.NotFound("Part.NotFound", "This part no longer exists.");

    public static Error QuantityRequired { get; } =
        Error.Validation("Part.QuantityRequired", "Enter the quantity in stock.");

    public static Error QuantityNegative { get; } =
        Error.Validation("Part.QuantityNegative", "The quantity in stock can't be negative.");

    public static Error VendorRepeated(string vendorName) =>
        Error.Validation(
            "Part.VendorRepeated",
            $"{vendorName} is listed twice. Give each entry a different SKU, or remove one."
        );
}
