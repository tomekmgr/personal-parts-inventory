using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Scan;

/// <summary>Finds the part that a scanned bag holds, without saving anything.</summary>
/// <param name="Text">The text of the QR code.</param>
public sealed record ReadBagQuery(string? Text) : IQuery<ScannedBagDto>;

/// <param name="Existing">The part in the inventory. Null if it isn't there yet.</param>
/// <param name="NewPart">What to add to the inventory if there is no such part. Otherwise null.</param>
/// <param name="ReceivedBefore">Bags of the same order line that are already in stock, newest first.</param>
/// <param name="Problem">Why TME couldn't be asked, so that the new part has only what the label says.</param>
public sealed record ScannedBagDto(
    BagLabel Label,
    PartDto? Existing,
    PartInput? NewPart,
    IReadOnlyList<ReceivedBagDto> ReceivedBefore,
    string? Problem
);

public sealed record ReceivedBagDto(int Quantity, DateTimeOffset ReceivedAt);
