using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <param name="UnitPrice">What one piece cost.</param>
/// <param name="BoughtOn">The day on which the money was spent. Null for today.</param>
public sealed record PurchaseInput(
    int? Quantity,
    decimal? UnitPrice,
    string? Currency,
    DateOnly? BoughtOn = null
);

/// <summary>Adds bought pieces to the stock, and their price to the average cost of the part.</summary>
public sealed record BuyPartCommand(Guid Id, PurchaseInput Purchase) : ICommand<PartDto>;

public sealed class BuyPartCommandHandler(
    IPartRepository parts,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<BuyPartCommand, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(BuyPartCommand command, CancellationToken ct)
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        var (quantity, unitPrice, currency, boughtOn) = command.Purchase;
        var bought = part.Buy(quantity, unitPrice, currency, clock.GetUtcNow(), boughtOn);
        if (bought.IsError)
        {
            return bought.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return PartDto.From(part);
    }
}
