namespace Ppi.Domain.Repositories;

public interface IReceivedBagRepository
{
    /// <summary>Says whether a bag of this order line was added before.</summary>
    Task<bool> ExistsAsync(string orderNumber, string sku, CancellationToken ct);

    void Add(ReceivedBag bag);
}
