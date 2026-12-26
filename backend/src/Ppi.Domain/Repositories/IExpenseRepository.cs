namespace Ppi.Domain.Repositories;

public interface IExpenseRepository
{
    Task<Expense?> FindAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Returns which items of invoices were added before.
    /// Get the lines from <see cref="ReceivedBag.InvoiceLineOf"/>.
    /// </summary>
    Task<List<string>> FindInvoiceLinesAsync(
        IReadOnlyCollection<string> lines,
        CancellationToken ct
    );

    void Add(Expense expense);

    void Remove(Expense expense);
}
