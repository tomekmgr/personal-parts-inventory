namespace Ppi.Domain.Repositories;

public interface IPartRepository
{
    /// <summary>Finds a part with its vendors, ready to be changed.</summary>
    Task<Part?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Returns which of the manufacturer part numbers are in the inventory.
    /// Get the numbers from <see cref="Part.NormalizeNumber"/>. The result is normalized too.
    /// </summary>
    Task<List<string>> FindManufacturerPartNumbersAsync(
        IReadOnlyCollection<string> numbers,
        CancellationToken ct
    );

    /// <summary>Adds a part, along with any of its vendors that are new.</summary>
    void Add(Part part);

    void Remove(Part part);
}
