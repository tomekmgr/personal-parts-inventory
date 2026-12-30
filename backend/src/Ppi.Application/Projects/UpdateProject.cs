using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Projects;

/// <summary>Replaces a project's name, notes and all its lines.</summary>
public sealed record UpdateProjectCommand(Guid Id, ProjectInput Project) : ICommand<ProjectDto>;

public sealed class UpdateProjectCommandHandler(
    IProjectRepository projects,
    ProjectLineWriter lines,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<UpdateProjectCommand, ProjectDto>
{
    public async Task<ErrorOr<ProjectDto>> HandleAsync(
        UpdateProjectCommand command,
        CancellationToken ct
    )
    {
        if (await projects.FindAsync(command.Id, ct) is not { } project)
        {
            return ProjectErrors.NotFound;
        }

        var input = command.Project;
        var updated = project.Update(input.Name, input.Notes, clock.GetUtcNow());
        if (updated.IsError)
        {
            return updated.Errors;
        }

        var priced = input.SetPricesOf(project, clock.GetUtcNow());
        if (priced.IsError)
        {
            return priced.Errors;
        }

        var phased = project.SetPhases(input.Phases.ToDetails(), clock.GetUtcNow());
        if (phased.IsError)
        {
            return phased.Errors;
        }

        var errors = await lines.ReplaceLinesAsync(project, input.Lines, ct);
        if (errors.Count > 0)
        {
            return errors;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ProjectDto.From(project);
    }
}
