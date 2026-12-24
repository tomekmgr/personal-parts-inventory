using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Parts;
using Ppi.Application.Scan;

namespace Ppi.Api.Controllers;

/// <summary>Bags of parts, identified by the QR code on their label.</summary>
[ApiController]
[Route("api/bags")]
public sealed class BagsController(IDispatcher dispatcher) : ControllerBase
{
    /// <summary>Finds the part that a scanned bag holds, without saving anything.</summary>
    [HttpPost("read")]
    public async Task<ActionResult<ScannedBagDto>> Read(
        ReadBagQuery query,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(query, cancellationToken);
        return result.Match<ActionResult<ScannedBagDto>>(bag => bag, errors => errors.ToProblem());
    }

    /// <summary>Adds a scanned bag to the stock.</summary>
    [HttpPost]
    public async Task<ActionResult<PartDto>> Receive(
        ReceiveBagCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<ActionResult<PartDto>>(part => part, errors => errors.ToProblem());
    }
}
