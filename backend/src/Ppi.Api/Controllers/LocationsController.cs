using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Locations;

namespace Ppi.Api.Controllers;

/// <summary>Places where parts are kept, such as drawers.</summary>
[ApiController]
[Route("api/locations")]
public sealed class LocationsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<LocationDto>>> List(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListLocationsQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<List<LocationDto>>>(
            locations => locations,
            errors => errors.ToProblem()
        );
    }

    /// <summary>The name is not in the path, because it can contain slashes.</summary>
    [HttpGet("contents")]
    public async Task<ActionResult<LocationContentsDto>> Get(
        string? name,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetLocationQuery(name),
            cancellationToken
        );
        return result.Match<ActionResult<LocationContentsDto>>(
            location => location,
            errors => errors.ToProblem()
        );
    }
}
