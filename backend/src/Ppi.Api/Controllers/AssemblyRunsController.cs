using ErrorOr;
using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Assembly;
using Ppi.Application.Dispatcher;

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

    [HttpPut("{id:guid}/boards/{number:int}")]
    public async Task<ActionResult<AssemblyRunDto>> MarkBoard(
        Guid id,
        int number,
        BoardStatusInput input,
        CancellationToken cancellationToken
    ) =>
        ToResponse(
            await dispatcher.DispatchCommandAsync(
                new MarkBoardCommand(id, number, input.Status),
                cancellationToken
            )
        );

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
