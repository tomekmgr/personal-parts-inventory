using ErrorOr;

namespace Ppi.Application.Import;

public static class ImportErrors
{
    public const int MaxParts = 100;

    public static Error NothingToImport { get; } =
        Error.Validation("Import.Nothing", "Enter at least one part number.");

    public static Error TooMany { get; } =
        Error.Validation("Import.TooMany", $"Import at most {MaxParts} parts at a time.");

    // These are conflicts, not failures, so that the user sees the message instead of "server error".
    public static Error KeyMissing { get; } =
        Error.Conflict("Import.KeyMissing", "The app has no TME key yet. Add yours in Settings.");

    public static Error KeyRejected { get; } =
        Error.Conflict("Import.KeyRejected", "TME rejected your key. Check it in Settings.");

    public static Error Busy { get; } =
        Error.Conflict("Import.Busy", "TME is limiting requests. Wait a minute, then try again.");

    public static Error Unavailable { get; } =
        Error.Conflict("Import.Unavailable", "TME didn't answer as expected. Try again later.");

    public static Error AlreadyInInventory(string number) =>
        Error.Conflict("Import.AlreadyInInventory", $"{number} is already in your inventory.");
}
