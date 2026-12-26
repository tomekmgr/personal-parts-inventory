using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Scan;

/// <summary>Finds the part that a scanned bag holds, without saving anything.</summary>
/// <param name="Text">The text of the QR code.</param>
public sealed record ReadBagQuery(string? Text) : IQuery<ScannedBagDto>;

/// <param name="Existing">The part in the inventory. Null if it isn't there yet.</param>
/// <param name="NewPart">What to add to the inventory if there is no such part. Otherwise null.</param>
/// <param name="ReceivedBefore">What is already in stock of the same order line, newest first.</param>
/// <param name="Price">What the vendor asks for one piece today if you buy as many as the bag holds. Null if unknown.</param>
/// <param name="Problem">Why the vendor couldn't be asked, so that the new part has only what the label says.</param>
public sealed record ScannedBagDto(
    BagLabel Label,
    PartDto? Existing,
    PartInput? NewPart,
    IReadOnlyList<ReceivedBagDto> ReceivedBefore,
    BagPriceDto? Price,
    string? Problem
);

public sealed record BagPriceDto(decimal Amount, string Currency);

/// <param name="FromInvoice">Whether an invoice was imported, instead of scanning the bag.</param>
public sealed record ReceivedBagDto(int Quantity, DateTimeOffset ReceivedAt, bool FromInvoice);
