using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Spending;
using Ppi.Domain;

namespace Ppi.Api.Controllers;

/// <summary>What was paid for parts and for everything else.</summary>
[ApiController]
[Route("api/spending")]
public sealed class SpendingController(IDispatcher dispatcher) : ControllerBase
{
    /// <summary>Lists what was spent in a year, or in the last year that has spending.</summary>
    [HttpGet]
    public async Task<ActionResult<SpendingDto>> Get(int? year, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetSpendingQuery(year),
            cancellationToken
        );
        return result.Match<ActionResult<SpendingDto>>(
            spending => spending,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Adds money that was spent on something other than parts.</summary>
    [HttpPost("expenses")]
    public async Task<IActionResult> CreateExpense(
        ExpenseDetails input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new CreateExpenseCommand(input),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Corrects money that was spent on something other than parts.</summary>
    [HttpPut("expenses/{id:guid}")]
    public async Task<IActionResult> UpdateExpense(
        Guid id,
        ExpenseDetails input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new UpdateExpenseCommand(id, input),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Deletes money that was spent on something other than parts.</summary>
    [HttpDelete("expenses/{id:guid}")]
    public async Task<IActionResult> DeleteExpense(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteExpenseCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Corrects the day on which pieces of a part were bought.</summary>
    [HttpPut("purchases/{id:guid}")]
    public async Task<IActionResult> ChangePurchaseDate(
        Guid id,
        PurchaseDateInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new ChangePurchaseDateCommand(id, input.Date),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Deletes what was paid for pieces of a part. Its stock and average cost stay as they are.</summary>
    [HttpDelete("purchases/{id:guid}")]
    public async Task<IActionResult> DeletePurchase(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeletePurchaseCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }
}
