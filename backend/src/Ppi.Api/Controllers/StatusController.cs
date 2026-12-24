using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/status")]
public sealed class StatusController(HealthCheckService healthChecks) : ControllerBase
{
    /// <summary>Tells the frontend whether the API can reach the database.</summary>
    [HttpGet]
    public async Task<ActionResult<StatusResponse>> Get(CancellationToken cancellationToken)
    {
        var report = await healthChecks.CheckHealthAsync(cancellationToken);
        return new StatusResponse(report.Status == HealthStatus.Healthy);
    }
}

public sealed record StatusResponse(bool DatabaseReachable);
