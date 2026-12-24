using Ppi.Domain;

namespace Ppi.Application.Parts;

/// <summary>A part that can be used instead of another one, and what helps to find it.</summary>
public sealed record SubstituteDto(
    Guid Id,
    string Name,
    string? ManufacturerPartNumber,
    string? Location,
    int QuantityInStock
)
{
    public static SubstituteDto From(Part part) =>
        new(part.Id, part.Name, part.ManufacturerPartNumber, part.Location, part.QuantityInStock);

    /// <summary>The substitutes of a part, with the largest stock first.</summary>
    public static IReadOnlyList<SubstituteDto> ListFor(Part part) => List(part.Substitutes);

    public static IReadOnlyList<SubstituteDto> List(IEnumerable<Part> parts) =>
        [
            .. parts
                .OrderByDescending(p => p.QuantityInStock)
                .ThenBy(p => p.Name)
                .ThenBy(p => p.Id)
                .Select(From),
        ];
}
