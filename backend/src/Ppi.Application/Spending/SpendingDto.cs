using Ppi.Application.Assembly;

namespace Ppi.Application.Spending;

/// <summary>All money that was spent in one year, on parts and on everything else.</summary>
/// <param name="Years">The years that have spending, newest first.</param>
/// <param name="Totals">One total for each currency, because the app doesn't convert between them.</param>
/// <param name="Entries">Newest first.</param>
public sealed record SpendingDto(
    IReadOnlyList<int> Years,
    int Year,
    IReadOnlyList<MoneyDto> Totals,
    IReadOnlyList<SpendingEntryDto> Entries
);

/// <param name="Name">The name of the part, or what else the money was spent on.</param>
/// <param name="Amount">What was paid in total.</param>
/// <param name="Currency">A three-letter code, such as EUR.</param>
/// <param name="Purchase">Which pieces were bought. Null if it isn't a part.</param>
public sealed record SpendingEntryDto(
    Guid Id,
    DateOnly Date,
    string Name,
    decimal Amount,
    string Currency,
    PurchasedPiecesDto? Purchase
);

/// <param name="PartId">Null if the part was deleted.</param>
/// <param name="UnitPrice">What one piece cost.</param>
public sealed record PurchasedPiecesDto(Guid? PartId, int Quantity, decimal UnitPrice);
