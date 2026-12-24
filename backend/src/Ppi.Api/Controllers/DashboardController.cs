using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dashboard;
using Ppi.Application.Dispatcher;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(IDispatcher dispatcher) : ControllerBase
{
    /// <summary>Says how many of each project the stock is enough for, and what is missing.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetDashboardQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<DashboardDto>>(
            dashboard => dashboard,
            errors => errors.ToProblem()
        );
    }
}
