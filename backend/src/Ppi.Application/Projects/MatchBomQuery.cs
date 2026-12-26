using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Projects;

/// <summary>
/// Finds the parts that the lines of a bill of materials mean, in the inventory first and then
/// in the vendor's catalog. Saves nothing.
/// </summary>
public sealed record MatchBomQuery(string? Vendor, IReadOnlyList<BomLineInput?>? Lines)
    : IQuery<BomMatchesDto>;

/// <param name="Links">Any web addresses on the line. Those that aren't product pages are ignored.</param>
public sealed record BomLineInput(string? PartNumber, IReadOnlyList<string?>? Links);

/// <param name="Lines">One result for each line of the query, in the same order.</param>
/// <param name="Problems">Why the vendor's catalog couldn't be searched. The inventory was searched anyway.</param>
public sealed record BomMatchesDto(
    IReadOnlyList<BomLineMatchDto> Lines,
    IReadOnlyList<string> Problems
);

/// <param name="PartNumber">The line's part number, or else the one from its product link.</param>
/// <param name="LinkNumber">What the product link is for, if there is one.</param>
/// <param name="Candidates">Parts that fit the line, the most likely first.</param>
/// <param name="Conflict">The line points to different products, so the user has to choose.</param>
public sealed record BomLineMatchDto(
    string? PartNumber,
    string? LinkNumber,
    IReadOnlyList<BomCandidateDto> Candidates,
    bool Conflict
);

/// <summary>Either a part from the inventory, or a new one from the vendor's catalog.</summary>
public sealed record BomCandidateDto(ProjectPartDto? Existing, PartInput? NewPart);
