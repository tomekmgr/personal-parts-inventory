using ErrorOr;

namespace Ppi.Domain;

public static class FinishedBoardErrors
{
    public static Error NotFound { get; } =
        Error.NotFound("FinishedBoard.NotFound", "This board is no longer in the list.");

    public static Error NotFinished { get; } =
        Error.Conflict("FinishedBoard.NotFinished", "This board still has open phases.");

    public static Error NotInStock { get; } =
        Error.Conflict("FinishedBoard.NotInStock", "This board isn't in stock any more.");

    public static Error Sold { get; } =
        Error.Conflict(
            "FinishedBoard.Sold",
            "This board was sold. Remove the sale first, which puts it back in stock."
        );

    public static Error QuantityOutOfRange { get; } =
        Error.Validation(
            "FinishedBoard.QuantityOutOfRange",
            $"The number of boards must be between 1 and {AssemblyLimits.Boards}."
        );

    public static Error DateOutOfRange { get; } =
        Error.Validation(
            "FinishedBoard.DateOutOfRange",
            "Enter a date after 1999 that isn't in the future."
        );

    public static Error ReasonRequired { get; } =
        Error.Validation("FinishedBoard.ReasonRequired", "Choose why it left the stock.");
}
