using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Balance;
using Ppi.Application.Dispatcher;

namespace Ppi.Api.Controllers;

/// <summary>What came in, what was spent, and what is left on the shelf.</summary>
[ApiController]
[Route("api/balance")]
public sealed class BalanceController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<BalanceDto>> Get(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(new GetBalanceQuery(), cancellationToken);
        return result.Match<ActionResult<BalanceDto>>(
            balance => balance,
            errors => errors.ToProblem()
        );
    }
}
