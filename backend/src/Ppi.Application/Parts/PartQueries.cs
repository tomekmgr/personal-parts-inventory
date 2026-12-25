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

/// <summary>Finds parts that seem to have the same parameters, with the largest stock first.</summary>
public sealed record FindSimilarPartsQuery(string? Name, string? Package) : IQuery<List<PartDto>>;

/// <summary>Finds parts whose text, vendor or SKU contains the search. No search finds every part.</summary>
public sealed record SearchPartsQuery(string? Search) : IQuery<List<PartDto>>;
