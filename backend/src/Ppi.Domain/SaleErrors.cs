using ErrorOr;

namespace Ppi.Domain;

public static class SaleErrors
{
    public static Error NotFound { get; } =
        Error.NotFound("Sale.NotFound", "This sale no longer exists.");

    public static Error QuantityRequired { get; } =
        Error.Validation("Sale.QuantityRequired", "Enter how many boards you sold.");

    public static Error PriceRequired { get; } =
        Error.Validation("Sale.PriceRequired", "Enter the price of one board.");

    public static Error DateOutOfRange { get; } =
        Error.Validation(
            "Sale.DateOutOfRange",
            "Enter a date after 1999 that isn't in the future."
        );

    public static Error FeeOutOfRange { get; } =
        Error.Validation("Sale.FeeOutOfRange", "The fee must be between 0 and 999,999,999.");

    public static Error NotEnoughInStock(int inStock) =>
        Error.Validation(
            "Sale.NotEnoughInStock",
            inStock == 0
                ? "There are no finished boards of this project in stock."
                : $"There are only {inStock} finished boards of this project in stock."
        );
}
