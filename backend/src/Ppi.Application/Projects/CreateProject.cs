using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Projects;

/// <summary>Creates a project, along with the new parts that its lines need. Saves all of it or nothing.</summary>
public sealed record CreateProjectCommand(ProjectInput Project) : ICommand<ProjectDto>;

public sealed class CreateProjectCommandHandler(
    IProjectRepository projects,
    ProjectLineWriter lines,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<CreateProjectCommand, ProjectDto>
{
    public async Task<ErrorOr<ProjectDto>> HandleAsync(
        CreateProjectCommand command,
        CancellationToken ct
    )
    {
        var input = command.Project;
        var created = Project.Create(input.Name, input.Notes, clock.GetUtcNow());
        if (created.IsError)
        {
            return created.Errors;
        }

        var project = created.Value;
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

        projects.Add(project);
        await unitOfWork.SaveChangesAsync(ct);
        return ProjectDto.From(project);
    }
}
