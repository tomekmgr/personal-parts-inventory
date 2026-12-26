using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Import;

/// <summary>Fetches parts from a vendor's catalog, without saving them.</summary>
public sealed record LookUpPartsQuery(string? Vendor, IReadOnlyList<string?>? Numbers)
    : IQuery<List<PartLookupDto>>;

/// <summary>What was found for one requested number. No matches means the vendor doesn't know it.</summary>
public sealed record PartLookupDto(string Number, IReadOnlyList<PartMatchDto> Matches);

/// <param name="ExistingPartId">The part in the inventory with the same manufacturer part number.</param>
public sealed record PartMatchDto(PartInput Part, Guid? ExistingPartId);
