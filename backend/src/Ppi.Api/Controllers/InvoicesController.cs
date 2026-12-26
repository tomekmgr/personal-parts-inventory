using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Invoices;
using Ppi.Application.Parts;

namespace Ppi.Api.Controllers;

/// <summary>Items of vendor invoices, which the browser reads from a file.</summary>
[ApiController]
[Route("api/invoices")]
public sealed class InvoicesController(IDispatcher dispatcher) : ControllerBase
{
    /// <summary>Finds the parts that invoices list, without saving anything.</summary>
    [HttpPost("read")]
    public async Task<ActionResult<ReadInvoicesDto>> Read(
        ReadInvoicesQuery query,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(query, cancellationToken);
        return result.Match<ActionResult<ReadInvoicesDto>>(
            found => found,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Adds the items of invoices to the stock.</summary>
    [HttpPost]
    public async Task<ActionResult<List<PartDto>>> Import(
        ImportInvoicesCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<ActionResult<List<PartDto>>>(
            parts => parts,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Gives items that were imported before the date of their invoice.</summary>
    [HttpPut("dates")]
    public async Task<IActionResult> SetDates(
        DateInvoicePurchasesCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }
}
