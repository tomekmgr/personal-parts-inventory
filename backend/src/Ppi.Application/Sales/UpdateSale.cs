using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Sales;

/// <summary>Corrects a sale. The boards that were sold stay the same.</summary>
public sealed record UpdateSaleCommand(Guid Id, SaleDetails Details) : ICommand<Updated>;

public sealed class UpdateSaleCommandHandler(
    ISaleRepository sales,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<UpdateSaleCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(UpdateSaleCommand command, CancellationToken ct)
    {
        if (await sales.FindAsync(command.Id, ct) is not { } sale)
        {
            return SaleErrors.NotFound;
        }

        var updated = sale.Update(command.Details, clock.GetUtcNow());
        if (updated.IsError)
        {
            return updated.Errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return updated;
    }
}
