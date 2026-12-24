namespace Ppi.Domain.Repositories;

public interface IPartRepository
{
    /// <summary>Finds a part with its vendors, ready to be changed.</summary>
    Task<Part?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>Adds a part, along with any of its vendors that are new.</summary>
    void Add(Part part);

    void Remove(Part part);
}
