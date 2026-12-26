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
    public static Error KeyMissing(string vendor) =>
        Error.Conflict(
            "Import.KeyMissing",
            $"The app has no {vendor} key yet. Add yours in Settings."
        );

    public static Error KeyRejected(string vendor) =>
        Error.Conflict("Import.KeyRejected", $"{vendor} rejected your key. Check it in Settings.");

    public static Error Busy(string vendor) =>
        Error.Conflict(
            "Import.Busy",
            $"{vendor} is limiting requests. Wait a minute, then try again."
        );

    public static Error Unavailable(string vendor) =>
        Error.Conflict(
            "Import.Unavailable",
            $"{vendor} didn't answer as expected. Try again later."
        );

    public static Error NoCatalog(string? vendor) =>
        Error.NotFound("Import.NoCatalog", $"The app can't fetch parts from \"{vendor}\".");

    public static Error AlreadyInInventory(string number) =>
        Error.Conflict("Import.AlreadyInInventory", $"{number} is already in your inventory.");
}
