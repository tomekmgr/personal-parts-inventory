namespace Ppi.Domain.Repositories;

public interface IPurchaseRepository
{
    Task<Purchase?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Returns what was bought with these items of invoices.
    /// Get the lines from <see cref="ReceivedBag.InvoiceLineOf"/>.
    /// </summary>
    Task<List<Purchase>> FindByInvoiceLinesAsync(
        IReadOnlyCollection<string> lines,
        CancellationToken ct
    );

    void Remove(Purchase purchase);
}
