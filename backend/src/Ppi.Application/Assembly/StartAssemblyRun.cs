using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>Starts building boards of a project. Takes nothing out of stock yet.</summary>
public sealed record StartAssemblyRunCommand(AssemblyRunInput Run) : ICommand<AssemblyRunDto>;

public sealed class StartAssemblyRunCommandHandler(
    IProjectRepository projects,
    IPartRepository parts,
    IAssemblyRunRepository runs,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<StartAssemblyRunCommand, AssemblyRunDto>
{
    public async Task<ErrorOr<AssemblyRunDto>> HandleAsync(
        StartAssemblyRunCommand command,
        CancellationToken ct
    )
    {
        var input = command.Run;
        if (await projects.FindAsync(input.ProjectId, ct) is not { } project)
        {
            return ProjectErrors.NotFound;
        }

        var steps = (input.Steps ?? []).Select(s => s ?? new AssemblyStepInput()).ToList();
        var byId = (
            await parts.FindManyAsync([.. steps.Select(s => s.PartId).OfType<Guid>()], ct)
        ).ToDictionary(p => p.Id);
        if (steps.Any(s => s.PartId is { } id && !byId.ContainsKey(id)))
        {
            return PartErrors.NotFound;
        }

        var run = AssemblyRun.Start(
            project,
            input.Boards,
            [.. (input.Phases ?? []).Select(p => new AssemblyPhaseDetails(p?.Name, p?.Kind))],
            [
                .. steps.Select(s => new AssemblyStepDetails(
                    s.Phase,
                    s.Quantity,
                    s.PartId is { } id ? byId[id] : null,
                    s.References,
                    s.Value,
                    s.UnitsEach
                )),
            ],
            clock.GetUtcNow()
        );
        if (run.IsError)
        {
            return run.Errors;
        }

        runs.Add(run.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return AssemblyRunDto.From(run.Value);
    }
}
