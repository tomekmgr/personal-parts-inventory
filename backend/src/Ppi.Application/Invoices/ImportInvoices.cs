using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Invoices;

/// <param name="PartId">The part in the inventory. Null to add <paramref name="NewPart"/>.</param>
/// <param name="Location">Where the part is kept now. Null to leave it where it is.</param>
/// <param name="UnitPrice">What one piece cost. Null to estimate it.</param>
public sealed record InvoiceItemToAdd(
    InvoiceItem? Item,
    Guid? PartId,
    PartInput? NewPart,
    int? Quantity,
    string? Location,
    decimal? UnitPrice,
    string? Currency
);

/// <summary>
/// Adds the items of a vendor's invoices to the stock, and their parts to the inventory if they are new.
/// Saves all of them, or none if any is invalid or was added before.
/// </summary>
public sealed record ImportInvoicesCommand(string? Vendor, IReadOnlyList<InvoiceItemToAdd?>? Items)
    : ICommand<List<PartDto>>;

public sealed class ImportInvoicesCommandHandler(
    IPartRepository parts,
    IVendorRepository vendors,
    IReceivedBagRepository bags,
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
        if (items.Count == 0)
        {
            return InvoiceErrors.NothingToImport;
        }

        if (items.Count > InvoiceErrors.MaxItems)
        {
            return InvoiceErrors.TooMany;
        }

        var lines = items
            .Select(i => ReceivedBag.InvoiceLineOf(i.Item?.InvoiceNumber, i.Item?.ItemNumber))
            .OfType<string>()
            .ToList();
        var added = (await bags.FindInvoiceLinesAsync(lines, ct)).ToHashSet();
        if (lines.Where(line => !added.Add(line)).Distinct().ToList() is [_, ..] repeated)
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
                item.Currency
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

        if (errors.Count > 0)
        {
            return errors;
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
