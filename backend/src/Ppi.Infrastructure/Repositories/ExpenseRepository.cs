using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class ExpenseRepository(PpiDbContext db) : IExpenseRepository
{
    public Task<Expense?> FindAsync(Guid id, CancellationToken ct) =>
        db.Expenses.FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<List<string>> FindInvoiceLinesAsync(
        IReadOnlyCollection<string> lines,
        CancellationToken ct
    ) =>
        db
            .Expenses.Where(e => lines.Contains(e.InvoiceLine!))
            .Select(e => e.InvoiceLine!)
            .ToListAsync(ct);

    public void Add(Expense expense) => db.Expenses.Add(expense);

    public void Remove(Expense expense) => db.Expenses.Remove(expense);
}
