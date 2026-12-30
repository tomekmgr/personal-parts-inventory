using ErrorOr;
using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Assembly;
using Ppi.Application.Dispatcher;
using Ppi.Application.Finished;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/assembly-runs")]
public sealed class AssemblyRunsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AssemblyRunSummaryDto>>> List(
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListAssemblyRunsQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<List<AssemblyRunSummaryDto>>>(
            runs => runs,
            errors => errors.ToProblem()
        );
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AssemblyRunDto>> Get(
        Guid id,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchQueryAsync(new GetAssemblyRunQuery(id), cancellationToken)
        );

    [HttpPost]
    public async Task<ActionResult<AssemblyRunDto>> Start(
        AssemblyRunInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new StartAssemblyRunCommand(input),
            cancellationToken
        );
        return result.Match<ActionResult<AssemblyRunDto>>(
            run => CreatedAtAction(nameof(Get), new { id = run.Id }, run),
            errors => errors.ToProblem()
        );
    }

    /// <summary>Marks steps as done on boards, and takes their parts out of stock.</summary>
    [HttpPost("{id:guid}/place")]
    public async Task<ActionResult<AssemblyRunDto>> Place(
        Guid id,
        PlacementsInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new PlacePartsCommand(id, input.Placements ?? [], Placed: true),
                cancellationToken
            )
        );

    /// <summary>Undoes <see cref="Place"/>, and puts the parts back in stock.</summary>
    [HttpPost("{id:guid}/unplace")]
    public async Task<ActionResult<AssemblyRunDto>> Unplace(
        Guid id,
        PlacementsInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new PlacePartsCommand(id, input.Placements ?? [], Placed: false),
                cancellationToken
            )
        );

    /// <summary>Uses a substitute for the boards on which a step is still open.</summary>
    [HttpPut("{id:guid}/steps/{stepId:guid}/part")]
    public async Task<ActionResult<AssemblyRunDto>> UsePart(
        Guid id,
        Guid stepId,
        StepPartInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new UsePartCommand(id, stepId, input.PartId),
                cancellationToken
            )
        );

    [HttpPut("{id:guid}/order")]
    public async Task<ActionResult<AssemblyRunDto>> Arrange(
        Guid id,
        MountOrderInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new ArrangeStepsCommand(id, input.Steps ?? []),
                cancellationToken
            )
        );

    /// <summary>Renames, reorders, adds and removes phases.</summary>
    [HttpPut("{id:guid}/phases")]
    public async Task<ActionResult<AssemblyRunDto>> ChangePhases(
        Guid id,
        PhasesInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new ChangePhasesCommand(id, input.Phases ?? []),
                cancellationToken
            )
        );

    /// <summary>Records the result of a test on a board, or that the work of a phase is done on it.</summary>
    [HttpPut("{id:guid}/phases/{phaseId:guid}/boards/{number:int}")]
    public async Task<ActionResult<AssemblyRunDto>> Check(
        Guid id,
        Guid phaseId,
        int number,
        CheckInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new CheckBoardCommand(id, phaseId, number, input.Passed),
                cancellationToken
            )
        );

    /// <summary>Makes new runs of the project start with the phases and the mount order of this run.</summary>
    [HttpPost("{id:guid}/save-to-project")]
    public async Task<IActionResult> SaveFlow(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new SaveFlowCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Puts all finished boards of the run in stock that aren't there yet.</summary>
    [HttpPost("{id:guid}/finished-boards")]
    public async Task<IActionResult> StockFinished(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new StockFinishedBoardsCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Gets the picture of the board. It never changes with the progress of the run.</summary>
    [HttpGet("{id:guid}/drawing")]
    public async Task<ActionResult<DrawingDto>> GetDrawing(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetDrawingQuery(id),
            cancellationToken
        );
        return result.Match<ActionResult<DrawingDto>>(
            drawing => drawing,
            errors => errors.ToProblem()
        );
    }

    [HttpPut("{id:guid}/drawing")]
    public async Task<IActionResult> SaveDrawing(
        Guid id,
        DrawingInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new SaveDrawingCommand(id, input.Data),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteAssemblyRunCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    private static ActionResult<AssemblyRunDto> ToResponse(ErrorOr<AssemblyRunDto> result) =>
        result.Match<ActionResult<AssemblyRunDto>>(run => run, errors => errors.ToProblem());
}
