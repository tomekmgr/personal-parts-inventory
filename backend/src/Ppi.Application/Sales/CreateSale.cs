using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Sales;

/// <param name="ProjectId">Null for boards of a project that was deleted.</param>
/// <param name="ProjectName">What the deleted project was called. Not used if there is an id.</param>
/// <param name="Quantity">How many boards were sold.</param>
public sealed record SaleInput(
    Guid? ProjectId,
    string? ProjectName,
    int? Quantity,
    SaleDetails Details
);

/// <summary>Sells finished boards of a project. The oldest ones leave the stock first.</summary>
public sealed record CreateSaleCommand(SaleInput Sale) : ICommand<Success>;

public sealed class CreateSaleCommandHandler(
    IFinishedBoardRepository boards,
    ISaleRepository sales,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CreateSaleCommand, Success>
{
    public async Task<ErrorOr<Success>> HandleAsync(CreateSaleCommand command, CancellationToken ct)
    {
        var input = command.Sale;
        var inStock = await boards.FindInStockAsync(input.ProjectId, input.ProjectName, ct);
        var created = Sale.Create(inStock, input.Quantity, input.Details, clock.GetUtcNow());
        if (created.IsError)
        {
            return created.Errors;
        }

        sales.Add(created.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success;
    }
}
