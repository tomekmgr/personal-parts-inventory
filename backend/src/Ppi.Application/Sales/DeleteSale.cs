using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Sales;

/// <summary>Removes a sale and puts its boards back in stock.</summary>
public sealed record DeleteSaleCommand(Guid Id) : ICommand<Deleted>;

public sealed class DeleteSaleCommandHandler(ISaleRepository sales, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteSaleCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> HandleAsync(DeleteSaleCommand command, CancellationToken ct)
    {
        if (await sales.FindAsync(command.Id, ct) is not { } sale)
        {
            return SaleErrors.NotFound;
        }

        sales.Remove(sale);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Deleted;
    }
}
