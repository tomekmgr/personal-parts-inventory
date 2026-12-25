using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Scan;

/// <summary>Adds a scanned bag to the stock, and its part to the inventory if it is new.</summary>
/// <param name="Text">The text of the QR code.</param>
/// <param name="PartId">The part in the inventory. Null to add <paramref name="NewPart"/>.</param>
/// <param name="UnitPrice">What one piece cost. Null to estimate it.</param>
/// <param name="Again">Whether to add a bag of an order line that is already in stock.</param>
public sealed record ReceiveBagCommand(
    string? Text,
    Guid? PartId,
    PartInput? NewPart,
    int? Quantity,
    string? Location,
    bool Again = false,
    decimal? UnitPrice = null,
    string? Currency = null
) : ICommand<PartDto>;

public sealed class ReceiveBagCommandHandler(
    IPartRepository parts,
    IVendorRepository vendors,
    IReceivedBagRepository bags,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<ReceiveBagCommand, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(ReceiveBagCommand command, CancellationToken ct)
    {
        var read = BagLabel.Read(command.Text);
        if (read.IsError)
        {
            return read.Errors;
        }

        var label = read.Value;
        if (
            !command.Again
            && label.OrderNumber is { } order
            && await bags.ExistsAsync(order, label.Sku, ct)
        )
        {
            return ScanErrors.AlreadyReceived;
        }

        var found = command.PartId is { } id
            ? await FindAsync(id, ct)
            : await AddAsync(command.NewPart ?? label.ToPart(), ct);
        if (found.IsError)
        {
            return found.Errors;
        }

        var part = found.Value;
        var bag = ReceivedBag.Create(
            part,
            label.Sku,
            label.OrderNumber,
            command.Quantity,
            command.Location,
            clock.GetUtcNow(),
            command.UnitPrice,
            command.Currency
        );
        if (bag.IsError)
        {
            return bag.Errors;
        }

        bags.Add(bag.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return PartDto.From(part);
    }

    private async Task<ErrorOr<Part>> FindAsync(Guid id, CancellationToken ct) =>
        await parts.FindAsync(id, ct) is { } part ? part : PartErrors.NotFound;

    private async Task<ErrorOr<Part>> AddAsync(PartInput input, CancellationToken ct)
    {
        // The part can have been added since the scan, for example on another device.
        if (
            Part.NormalizeNumber(input.ManufacturerPartNumber) is { } number
            && (await parts.FindByManufacturerPartNumbersAsync([number], ct)) is [var existing, ..]
        )
        {
            return await FindAsync(existing.Id, ct);
        }

        var created = Part.Create(
            (input with { QuantityInStock = 0 }).ToDetails(),
            clock.GetUtcNow()
        );
        if (created.IsError)
        {
            return created.Errors;
        }

        var part = created.Value;
        var errors = await part.ReplaceVendorsAsync(input.Vendors, vendors, ct);
        if (errors.Count > 0)
        {
            return errors;
        }

        parts.Add(part);
        return part;
    }
}
