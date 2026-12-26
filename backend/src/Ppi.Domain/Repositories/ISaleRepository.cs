namespace Ppi.Domain.Repositories;

public interface ISaleRepository
{
    /// <summary>Returns a sale with its boards.</summary>
    Task<Sale?> FindAsync(Guid id, CancellationToken ct);

    void Add(Sale sale);

    /// <summary>Removes a sale and puts its boards back in stock.</summary>
    void Remove(Sale sale);
}
