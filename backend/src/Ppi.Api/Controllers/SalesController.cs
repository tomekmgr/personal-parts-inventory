using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Sales;
using Ppi.Domain;

namespace Ppi.Api.Controllers;

/// <summary>Finished boards that were sold.</summary>
[ApiController]
[Route("api/sales")]
public sealed class SalesController(IDispatcher dispatcher) : ControllerBase
{
    /// <summary>Lists the sales of a year, or of the last year that has sales.</summary>
    [HttpGet]
    public async Task<ActionResult<SalesDto>> Get(int? year, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetSalesQuery(year),
            cancellationToken
        );
        return result.Match<ActionResult<SalesDto>>(sales => sales, errors => errors.ToProblem());
    }

    /// <summary>Sells finished boards of a project. The oldest ones leave the stock first.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(SaleInput input, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new CreateSaleCommand(input),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Corrects a sale. The boards that were sold stay the same.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        SaleDetails input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new UpdateSaleCommand(id, input),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Removes a sale and puts its boards back in stock.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteSaleCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }
}
