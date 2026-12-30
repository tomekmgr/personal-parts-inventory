using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Assembly;
using Ppi.Application.Dispatcher;
using Ppi.Application.Projects;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProjectSummaryDto>>> List(
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListProjectsQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<List<ProjectSummaryDto>>>(
            projects => projects,
            errors => errors.ToProblem()
        );
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProjectDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetProjectQuery(id),
            cancellationToken
        );
        return result.Match<ActionResult<ProjectDto>>(
            project => project,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Gets the picture of the board that new runs start with.</summary>
    [HttpGet("{id:guid}/drawing")]
    public async Task<ActionResult<DrawingDto>> GetDrawing(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetProjectDrawingQuery(id),
            cancellationToken
        );
        return result.Match<ActionResult<DrawingDto>>(
            drawing => drawing,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Finds parts for the lines of a bill of materials, without saving anything.</summary>
    [HttpPost("match")]
    public async Task<ActionResult<BomMatchesDto>> Match(
        MatchBomQuery query,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(query, cancellationToken);
        return result.Match<ActionResult<BomMatchesDto>>(
            matches => matches,
            errors => errors.ToProblem()
        );
    }

    [HttpPost]
    public async Task<ActionResult<ProjectDto>> Create(
        ProjectInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new CreateProjectCommand(input),
            cancellationToken
        );
        return result.Match<ActionResult<ProjectDto>>(
            project => CreatedAtAction(nameof(Get), new { id = project.Id }, project),
            errors => errors.ToProblem()
        );
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProjectDto>> Update(
        Guid id,
        ProjectInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new UpdateProjectCommand(id, input),
            cancellationToken
        );
        return result.Match<ActionResult<ProjectDto>>(
            project => project,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Sets how many boards of a project the user wants to build.</summary>
    [HttpPut("{id:guid}/plan")]
    public async Task<IActionResult> Plan(
        Guid id,
        ProjectPlanInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new PlanProjectCommand(id, input.Quantity),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteProjectCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }
}
