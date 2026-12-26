using ErrorOr;

namespace Ppi.Domain;

public static class SpendingErrors
{
    public static Error NotFound { get; } =
        Error.NotFound("Spending.NotFound", "This spending no longer exists.");

    public static Error DateRequired { get; } =
        Error.Validation("Spending.DateRequired", "Enter the date.");

    public static Error DateOutOfRange { get; } =
        Error.Validation(
            "Spending.DateOutOfRange",
            "The date must be after 1999 and can't be in the future."
        );

    public static Error NameRequired { get; } =
        Error.Validation("Spending.NameRequired", "Enter what you spent it on.");

    public static Error AmountRequired { get; } =
        Error.Validation("Spending.AmountRequired", "Enter what you paid.");
}
