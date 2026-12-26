using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Finished;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Changes the mount order of a run, and which phase each step is in.</summary>
public sealed record ArrangeStepsCommand(Guid RunId, IReadOnlyList<MountOrderStepInput> Steps)
    : ICommand<AssemblyRunDto>;

public sealed class ArrangeStepsCommandHandler(
    IAssemblyRunRepository runs,
    FinishedStock finished,
    IUnitOfWork unitOfWork
) : ICommandHandler<ArrangeStepsCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        ArrangeStepsCommand command,
        CancellationToken ct
    )
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        var finishedBefore = run.FinishedBoards();
        var arranged = run.Arrange([.. command.Steps.Select(s => (s.Id, s.PhaseId))]);
        if (arranged.IsError)
        {
            return arranged.Errors;
        }

        await finished.UpdateAsync(run, finishedBefore, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run);
    }
}
