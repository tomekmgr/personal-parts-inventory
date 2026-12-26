using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Invoices;

/// <param name="PartId">The part in the inventory. Null to add <paramref name="NewPart"/>.</param>
/// <param name="Location">Where the part is kept now. Null to leave it where it is.</param>
/// <param name="UnitPrice">What one piece cost. Null to estimate it.</param>
/// <param name="IssuedOn">The date of the invoice. Null for today.</param>
/// <param name="PaidQuantity">How many pieces were paid for, if some were used already. Null for all.</param>
public sealed record InvoiceItemToAdd(
    InvoiceItem? Item,
    Guid? PartId,
    PartInput? NewPart,
    int? Quantity,
    string? Location,
    decimal? UnitPrice,
    string? Currency,
    DateOnly? IssuedOn = null,
    int? PaidQuantity = null
);

/// <summary>
/// Adds the items of a vendor's invoices to the stock, and their parts to the inventory if they are new.
/// Other costs on the invoices, such as delivery, are added to the spending.
/// Saves all of them, or none if any is invalid or was added before.
/// </summary>
public sealed record ImportInvoicesCommand(
    string? Vendor,
    IReadOnlyList<InvoiceItemToAdd?>? Items,
    IReadOnlyList<InvoiceCost?>? Costs = null
) : ICommand<List<PartDto>>;

public sealed class ImportInvoicesCommandHandler(
    IPartRepository parts,
    IVendorRepository vendors,
    IReceivedBagRepository bags,
    IPurchaseRepository purchases,
    IExpenseRepository expenses,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<ImportInvoicesCommand, List<PartDto>>
{
    public async Task<ErrorOr<List<PartDto>>> HandleAsync(
        ImportInvoicesCommand command,
        CancellationToken ct
    )
    {
        var items = (command.Items ?? []).OfType<InvoiceItemToAdd>().ToList();
        var costs = (command.Costs ?? []).OfType<InvoiceCost>().ToList();
        if (items.Count + costs.Count == 0)
        {
            return InvoiceErrors.NothingToImport;
        }

        if (items.Count + costs.Count > InvoiceErrors.MaxItems)
        {
            return InvoiceErrors.TooMany;
        }

        var lines = items
            .Select(i => ReceivedBag.InvoiceLineOf(i.Item?.InvoiceNumber, i.Item?.ItemNumber))
            .OfType<string>()
            .ToList();
        var costLines = costs.Select(c => c.Line).OfType<string>().ToList();
        HashSet<string> added =
        [
            .. await bags.FindInvoiceLinesAsync(lines, ct),
            .. await expenses.FindInvoiceLinesAsync(costLines, ct),
        ];
        if (
            lines.Concat(costLines).Where(line => !added.Add(line)).Distinct().ToList()
            is [_, ..] repeated
        )
        {
            return repeated.ConvertAll(InvoiceErrors.AlreadyAdded);
        }

        var now = clock.GetUtcNow();
        List<Error> errors = [];
        List<Part> changed = [];
        // New parts aren't saved yet, so a second item of the same part wouldn't find them in the database.
        Dictionary<string, Part> newParts = [];
        foreach (var item in items)
        {
            var found = await FindOrAddAsync(command.Vendor, item, newParts, now, ct);
            if (found.IsError)
            {
                errors.AddRange(found.Errors.Select(e => Label(e, item)));
                continue;
            }

            var part = found.Value;
            var received = ReceivedBag.CreateFromInvoice(
                part,
                item.Item?.InvoiceNumber,
                item.Item?.ItemNumber,
                item.Item?.Sku,
                item.Item?.OrderNumber,
                item.Quantity,
                item.Location,
                now,
                item.UnitPrice,
                item.Currency,
                item.IssuedOn,
                item.PaidQuantity
            );
            if (received.IsError)
            {
                errors.AddRange(received.Errors.Select(e => Label(e, item)));
                continue;
            }

            bags.Add(received.Value);
            if (!changed.Contains(part))
            {
                changed.Add(part);
            }
        }

        foreach (var cost in costs)
        {
            var expense = Expense.CreateFromInvoice(
                cost.InvoiceNumber,
                cost.ItemNumber,
                new(
                    cost.IssuedOn ?? DateOnly.FromDateTime(now.UtcDateTime),
                    cost.Name,
                    cost.Amount,
                    cost.Currency
                ),
                now
            );
            if (expense.IsError)
            {
                errors.AddRange(expense.Errors);
                continue;
            }

            expenses.Add(expense.Value);
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        // Only left from parts that were deleted since. The new purchases take their place, or the
        // money would count twice.
        foreach (var purchase in await purchases.FindByInvoiceLinesAsync(lines, ct))
        {
            purchases.Remove(purchase);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return changed.ConvertAll(PartDto.From);
    }

    private async Task<ErrorOr<Part>> FindOrAddAsync(
        string? vendor,
        InvoiceItemToAdd item,
        Dictionary<string, Part> newParts,
        DateTimeOffset now,
        CancellationToken ct
    )
    {
        if (item.PartId is { } id)
        {
            return await parts.FindAsync(id, ct) is { } part ? part : PartErrors.NotFound;
        }

        if (item.Item?.CleanSku is null)
        {
            return InvoiceErrors.SkuRequired;
        }

        var input = item.NewPart ?? item.Item.ToPart(vendor);
        var number =
            Part.NormalizeNumber(input.ManufacturerPartNumber)
            ?? item.Item.CleanSku.ToUpperInvariant();
        if (newParts.TryGetValue(number, out var known))
        {
            return known;
        }

        var added = await parts.FindOrAddAsync(input, vendors, now, ct);
        if (!added.IsError)
        {
            newParts.Add(number, added.Value);
        }

        return added;
    }

    /// <summary>Says which part an error is about.</summary>
    private static Error Label(Error error, InvoiceItemToAdd item) =>
        item.Item?.CleanSku is { } sku
            ? Error.Validation(error.Code, $"{sku}: {error.Description}")
            : error;
}
