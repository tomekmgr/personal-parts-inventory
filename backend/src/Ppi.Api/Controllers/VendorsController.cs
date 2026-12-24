using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Vendors;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/vendors")]
public sealed class VendorsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<VendorDto>>> List(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(new ListVendorsQuery(), cancellationToken);
        return result.Match<ActionResult<List<VendorDto>>>(
            vendors => vendors,
            errors => errors.ToProblem()
        );
    }
}
