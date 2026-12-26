namespace Ppi.Domain.Repositories;

public interface IPartRepository
{
    /// <summary>Finds a part with its vendors and substitutes, ready to be changed.</summary>
    Task<Part?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Returns which of the manufacturer part numbers are in the inventory.
    /// Get the numbers from <see cref="Part.NormalizeNumber"/>. The result is normalized too.
    /// </summary>
    Task<List<string>> FindManufacturerPartNumbersAsync(
        IReadOnlyCollection<string> numbers,
        CancellationToken ct
    );

    /// <summary>Finds parts with their substitutes by id. Ids that don't exist are left out.</summary>
    Task<List<Part>> FindManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Finds parts by manufacturer part number, oldest first.
    /// Get the numbers from <see cref="Part.NormalizeNumber"/>.
    /// </summary>
    Task<List<Part>> FindByManufacturerPartNumbersAsync(
        IReadOnlyCollection<string> numbers,
        CancellationToken ct
    );

    /// <summary>Finds the parts that a vendor sells, with all their vendors.</summary>
    /// <param name="vendor">The vendor's name, from <see cref="Vendor.Normalize"/>.</param>
    Task<List<Part>> FindSoldByAsync(string vendor, CancellationToken ct);

    /// <summary>Adds a part, along with any of its vendors that are new.</summary>
    void Add(Part part);

    void Remove(Part part);

    void Remove(SubstituteGroup group);
}
