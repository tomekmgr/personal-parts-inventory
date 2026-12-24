using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Status;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/status")]
public sealed class StatusController(IDispatcher dispatcher) : ControllerBase
{
    /// <summary>Tells the frontend whether the API can reach the database.</summary>
    [HttpGet]
    public async Task<ActionResult<StatusDto>> Get(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(new GetStatusQuery(), cancellationToken);
        return result.Match<ActionResult<StatusDto>>(
            status => status,
            errors => errors.ToProblem()
        );
    }
}
