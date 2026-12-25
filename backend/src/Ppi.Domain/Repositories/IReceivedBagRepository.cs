namespace Ppi.Domain.Repositories;

public interface IReceivedBagRepository
{
    /// <summary>
    /// Says whether a bag of this order line was added before, or the same part of the order from an invoice.
    /// </summary>
    /// <param name="orderLine">The order and its line, such as "12345678/3".</param>
    /// <param name="order">The order without its line, such as "12345678".</param>
    Task<bool> ExistsAsync(string orderLine, string order, string sku, CancellationToken ct);

    /// <summary>
    /// Returns which items of invoices were added before.
    /// Get the lines from <see cref="ReceivedBag.InvoiceLineOf"/>.
    /// </summary>
    Task<List<string>> FindInvoiceLinesAsync(
        IReadOnlyCollection<string> lines,
        CancellationToken ct
    );

    void Add(ReceivedBag bag);
}
