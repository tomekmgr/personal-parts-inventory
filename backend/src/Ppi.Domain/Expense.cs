using ErrorOr;

namespace Ppi.Domain;

/// <summary>
/// Money that was spent on something other than parts, such as delivery or a tool.
/// What was paid for parts is a <see cref="Purchase"/>.
/// </summary>
public sealed class Expense
{
    public const int NameLength = 200;

    // For EF Core.
    private Expense() { }

    public Guid Id { get; private set; }
    public DateOnly Date { get; private set; }
    public string Name { get; private set; } = null!;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = null!;

    /// <summary>
    /// The invoice and the item on it, such as "1234567890/3", to notice when it is about to be added again.
    /// Null if the user entered it.
    /// </summary>
    public string? InvoiceLine { get; private set; }

    /// <summary>Creates an expense, or returns every rule that the values break.</summary>
    public static ErrorOr<Expense> Create(ExpenseDetails details, DateTimeOffset now)
    {
        var expense = new Expense { Id = Guid.CreateVersion7() };
        var updated = expense.Update(details, now);
        return updated.IsError ? updated.Errors : expense;
    }

    /// <summary>Creates an expense from an item on an invoice that isn't a part, such as delivery.</summary>
    public static ErrorOr<Expense> CreateFromInvoice(
        string? invoiceNumber,
        string? itemNumber,
        ExpenseDetails details,
        DateTimeOffset now
    )
    {
        if (ReceivedBag.InvoiceLineOf(invoiceNumber, itemNumber) is not { } line)
        {
            return ReceivedBagErrors.InvoiceRequired;
        }

        List<Error> errors = [];
        ReceivedBag.CheckInvoiceLine(errors, line);
        var created = Create(details, now);
        errors.AddRange(created.ErrorsOrEmptyList);
        if (errors.Count > 0)
        {
            return errors;
        }

        created.Value.InvoiceLine = line;
        return created;
    }

    /// <summary>Replaces the values, or changes nothing and returns every rule that they break.</summary>
    public ErrorOr<Updated> Update(ExpenseDetails details, DateTimeOffset now)
    {
        var name = Text.Clean(details.Name);
        var price = Price.Create(details.Amount, details.Currency);

        List<Error> errors = [];
        SpendingDate.Check(errors, details.Date, now);
        if (name is null)
        {
            errors.Add(SpendingErrors.NameRequired);
        }

        Text.CheckLength(errors, name, NameLength, "Spending.Name", "name");
        if (details.Amount is null)
        {
            errors.Add(SpendingErrors.AmountRequired);
        }

        errors.AddRange(price.ErrorsOrEmptyList);
        if (errors.Count > 0)
        {
            return errors;
        }

        Date = details.Date!.Value;
        Name = name!;
        Amount = price.Value!.Amount;
        Currency = price.Value.Currency;
        return Result.Updated;
    }
}

/// <summary>What a user enters about an expense. <see cref="Expense"/> checks it.</summary>
public sealed record ExpenseDetails(
    DateOnly? Date,
    string? Name,
    decimal? Amount,
    string? Currency
);
