using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <summary>Counts a part as it is bought again, for example because it was itemized by mistake.</summary>
public sealed record StopItemizingPartCommand(Guid Id) : ICommand<PartDto>;

public sealed class StopItemizingPartCommandHandler(
    IPartRepository parts,
    IProjectRepository projects,
    IAssemblyRunRepository runs,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<StopItemizingPartCommand, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(
        StopItemizingPartCommand command,
        CancellationToken ct
    )
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        if (part.IsItemized && (await runs.FindUsingPartAsync(part.Id, ct)).Count > 0)
        {
            return PartErrors.ItemizedInRun;
        }

        var stopped = part.StopItemizing(clock.GetUtcNow());
        if (stopped.IsError)
        {
            return stopped.Errors;
        }

        foreach (var project in await projects.FindUsingPartAsync(part.Id, ct))
        {
            foreach (var line in project.Lines.Where(l => l.PartId == part.Id))
            {
                line.ChangeUnitsEach(null, wasItemized: true);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return PartDto.From(part);
    }
}
