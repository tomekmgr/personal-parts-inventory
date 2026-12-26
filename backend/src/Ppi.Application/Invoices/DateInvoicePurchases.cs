using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Invoices;

/// <param name="ItemNumber">Where the item is on the invoice, such as "3".</param>
public sealed record InvoiceItemDate(string? InvoiceNumber, string? ItemNumber, DateOnly? IssuedOn);

/// <summary>
/// Gives items that were imported before the date of their invoice. Until then they have the day on
/// which they were imported. Items that weren't imported are ignored.
/// </summary>
public sealed record DateInvoicePurchasesCommand(IReadOnlyList<InvoiceItemDate?>? Items)
    : ICommand<Updated>;

public sealed class DateInvoicePurchasesCommandHandler(
    IPurchaseRepository purchases,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<DateInvoicePurchasesCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(
        DateInvoicePurchasesCommand command,
        CancellationToken ct
    )
    {
        Dictionary<string, DateOnly?> dates = [];
        foreach (var item in (command.Items ?? []).OfType<InvoiceItemDate>())
        {
            if (ReceivedBag.InvoiceLineOf(item.InvoiceNumber, item.ItemNumber) is { } line)
            {
                dates[line] = item.IssuedOn;
            }
        }

        if (dates.Count > InvoiceErrors.MaxItems)
        {
            return InvoiceErrors.TooMany;
        }

        foreach (var purchase in await purchases.FindByInvoiceLinesAsync(dates.Keys, ct))
        {
            var changed = purchase.ChangeDate(dates[purchase.InvoiceLine!], clock.GetUtcNow());
            if (changed.IsError)
            {
                return changed.Errors;
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
