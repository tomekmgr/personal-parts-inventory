using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Finished;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Renames, reorders, adds and removes phases of a run. What was placed stays placed.</summary>
public sealed record ChangePhasesCommand(Guid RunId, IReadOnlyList<PhaseChangeInput?> Phases)
    : ICommand<AssemblyRunDto>;

public sealed class ChangePhasesCommandHandler(
    IAssemblyRunRepository runs,
    FinishedStock finished,
    IUnitOfWork unitOfWork
) : ICommandHandler<ChangePhasesCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        ChangePhasesCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        var finishedBefore = run.FinishedBoards();
        var changed = run.ChangePhases([
            .. command.Phases.Select(p => new PhaseChange(
                p?.Id,
                p?.Name,
                p?.Kind,
                p?.TakesStepsOf ?? []
            )),
        ]);
        if (changed.IsError)
        {
            return changed.Errors;
        }

        await finished.UpdateAsync(run, finishedBefore, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
