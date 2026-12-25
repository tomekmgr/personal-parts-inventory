using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Locations;

/// <summary>Lists the places where parts are kept. Names that differ only in case are the same place.</summary>
public sealed record ListLocationsQuery : IQuery<List<LocationDto>>;

/// <param name="Parts">How many different parts are kept there.</param>
public sealed record LocationDto(string Name, int Parts);

/// <summary>Finds the parts that are kept in one place. A place without parts isn't an error, because it may be empty now.</summary>
public sealed record GetLocationQuery(string? Name) : IQuery<LocationContentsDto>;

public sealed record LocationContentsDto(string Name, List<PartDto> Parts);
