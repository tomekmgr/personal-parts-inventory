using Ppi.Application.Abstractions;

namespace Ppi.Application.Parts;

public sealed record GetPartQuery(Guid Id) : IQuery<PartDto>;

/// <summary>Lists what the user paid for a part, newest first.</summary>
public sealed record ListPurchasesQuery(Guid PartId) : IQuery<List<PurchaseDto>>;

/// <param name="UnitPrice">The price of one piece.</param>
public sealed record PurchaseDto(
    Guid Id,
    int Quantity,
    decimal UnitPrice,
    string Currency,
    DateTimeOffset AddedAt
);

/// <summary>Asks a vendor what it charges today for the parts that have its SKU.</summary>
public sealed record ListVendorPricesQuery(string Vendor) : IQuery<List<PartPriceDto>>;

/// <param name="Amount">The price of one piece if you buy as many as there are in stock.</param>
public sealed record PartPriceDto(Guid PartId, decimal Amount, string Currency);

/// <summary>Finds parts that seem to have the same parameters, with the largest stock first.</summary>
public sealed record FindSimilarPartsQuery(string? Name, string? Package) : IQuery<List<PartDto>>;

/// <summary>
/// Finds parts whose text, vendor or SKU contains the search. No search finds every part.
/// Pages start at 1, and a page after the last one gives the last one. No page size gives all parts at once.
/// </summary>
public sealed record SearchPartsQuery(string? Search, int Page = 1, int? PageSize = null)
    : IQuery<PartsPageDto>;
