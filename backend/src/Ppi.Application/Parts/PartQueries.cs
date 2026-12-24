using Ppi.Application.Abstractions;

namespace Ppi.Application.Parts;

public sealed record GetPartQuery(Guid Id) : IQuery<PartDto>;

/// <summary>Finds parts that seem to have the same parameters, with the largest stock first.</summary>
public sealed record FindSimilarPartsQuery(string? Name, string? Package) : IQuery<List<PartDto>>;

/// <summary>Finds parts whose text, vendor or SKU contains the search. No search finds every part.</summary>
public sealed record SearchPartsQuery(string? Search) : IQuery<List<PartDto>>;
