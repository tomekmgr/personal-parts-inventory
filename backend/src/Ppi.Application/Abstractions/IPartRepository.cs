using Ppi.Domain;

namespace Ppi.Application.Abstractions;

public interface IPartRepository
{
    /// <summary>Finds parts, with their vendors, whose text contains the search. No search finds every part.</summary>
    Task<IReadOnlyList<Part>> SearchAsync(string? search, CancellationToken cancellationToken);

    Task<Part?> FindAsync(Guid id, CancellationToken cancellationToken);

    void Add(Part part);

    void Remove(Part part);
}
