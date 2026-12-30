using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Assembly;

/// <summary>
/// Saves the phases, the mount order and the board picture of a run on its project. New runs start with them,
/// also when this one is deleted.
/// </summary>
public sealed record SaveFlowCommand(Guid RunId) : ICommand<Updated>;

public sealed class SaveFlowCommandHandler(
    IAssemblyRunRepository runs,
    IProjectRepository projects,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<SaveFlowCommand, Updated>
{
    public async Task<ErrorOr<Updated>> HandleAsync(SaveFlowCommand command, CancellationToken ct)
    {
        if (await runs.FindAsync(command.RunId, ct) is not { } run)
        {
            return AssemblyErrors.RunNotFound;
        }

        if (await projects.FindAsync(run.ProjectId, ct) is not { } project)
        {
            return ProjectErrors.NotFound;
        }

        var saved = project.SaveFlow(run, clock.GetUtcNow());
        if (saved.IsError)
        {
            return saved.Errors;
        }

        // A run without a picture doesn't take away the one that the project has.
        if (await runs.FindDrawingAsync(run.Id, ct) is { } drawing)
        {
            if (await projects.FindDrawingAsync(project.Id, ct) is { } before)
            {
                before.Replace(drawing);
            }
            else
            {
                projects.AddDrawing(ProjectDrawing.Create(project.Id, drawing));
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Updated;
    }
}
