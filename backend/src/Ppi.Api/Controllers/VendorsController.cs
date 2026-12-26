using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Parts;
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

    /// <summary>Asks a vendor for today's prices of all parts, without saving them.</summary>
    [HttpGet("{vendor}/prices")]
    public async Task<ActionResult<List<PartPriceDto>>> ListPrices(
        string vendor,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListVendorPricesQuery(vendor),
            cancellationToken
        );
        return result.Match<ActionResult<List<PartPriceDto>>>(
            prices => prices,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Replaces a vendor's prices of all parts with today's.</summary>
    [HttpPost("{vendor}/prices")]
    public async Task<ActionResult<UpdatedVendorPricesDto>> UpdatePrices(
        string vendor,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new UpdateVendorPricesCommand(vendor),
            cancellationToken
        );
        return result.Match<ActionResult<UpdatedVendorPricesDto>>(
            updated => updated,
            errors => errors.ToProblem()
        );
    }
}
