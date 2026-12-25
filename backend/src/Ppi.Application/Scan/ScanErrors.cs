using ErrorOr;

namespace Ppi.Application.Scan;

public static class ScanErrors
{
    public static Error NotABagLabel { get; } =
        Error.Validation(
            "Scan.NotABagLabel",
            "This code isn't from a TME bag or a location label. On a bag, scan the big QR code with the part number."
        );

    public static Error AlreadyReceived { get; } =
        Error.Conflict(
            "Scan.AlreadyReceived",
            "This bag was already added to your stock. Scan it again if you want to add it once more."
        );
}
