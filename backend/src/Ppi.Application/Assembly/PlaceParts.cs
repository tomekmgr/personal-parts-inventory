using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Marks steps as done on boards and takes their parts out of stock, or undoes that.</summary>
/// <param name="Placed">False to put the parts back.</param>
public sealed record PlacePartsCommand(
    Guid RunId,
    IReadOnlyList<PlacementInput> Placements,
    bool Placed
) : ICommand<AssemblyRunDto>;

public sealed class PlacePartsCommandHandler(
    IAssemblyRunRepository runs,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<PlacePartsCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        PlacePartsCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        var now = clock.GetUtcNow();
        foreach (var (stepId, board) in command.Placements)
        {
            var changed = command.Placed
                ? run.Place(stepId, board, now)
                : run.Unplace(stepId, board, now);
            if (changed.IsError)
            {
                return changed.Errors;
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
