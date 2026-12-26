using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Finished;

namespace Ppi.Api.Controllers;

/// <summary>The stock of finished boards.</summary>
[ApiController]
[Route("api/finished-boards")]
public sealed class FinishedBoardsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<FinishedBoardDto>>> List(
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListFinishedBoardsQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<List<FinishedBoardDto>>>(
            boards => boards,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Puts boards in stock that weren't built in a run.</summary>
    [HttpPost]
    public async Task<IActionResult> Add(
        FinishedBoardsInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new AddFinishedBoardsCommand(input),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Takes a board out of stock without a sale.</summary>
    [HttpPut("{id:guid}/leave")]
    public async Task<IActionResult> TakeOut(
        Guid id,
        LeaveInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new TakeOutFinishedBoardCommand(id, input),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Undoes <see cref="TakeOut"/>.</summary>
    [HttpDelete("{id:guid}/leave")]
    public async Task<IActionResult> PutBack(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new PutBackFinishedBoardCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Deletes a board from the list, as if it had never been in stock.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteFinishedBoardCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }
}
