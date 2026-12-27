using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Import;
using Ppi.Application.Parts;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/parts")]
public sealed class PartsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PartsPageDto>> Search(
        string? search,
        CancellationToken cancellationToken,
        int page = 1,
        int? pageSize = null
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new SearchPartsQuery(search, page, pageSize),
            cancellationToken
        );
        return result.Match<ActionResult<PartsPageDto>>(
            found => found,
            errors => errors.ToProblem()
        );
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PartDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(new GetPartQuery(id), cancellationToken);
        return result.Match<ActionResult<PartDto>>(part => part, errors => errors.ToProblem());
    }

    /// <summary>Finds parts whose description lists the same parameters.</summary>
    [HttpGet("similar")]
    public async Task<ActionResult<List<PartDto>>> FindSimilar(
        string? name,
        string? package,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new FindSimilarPartsQuery(name, package),
            cancellationToken
        );
        return result.Match<ActionResult<List<PartDto>>>(
            parts => parts,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Records that two parts can replace each other.</summary>
    [HttpPut("{id:guid}/substitutes/{substituteId:guid}")]
    public async Task<IActionResult> AddSubstitute(
        Guid id,
        Guid substituteId,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new AddSubstituteCommand(id, substituteId),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Records that a part can't replace any other part.</summary>
    [HttpDelete("{id:guid}/substitutes")]
    public async Task<IActionResult> RemoveSubstitute(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new RemoveSubstituteCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    [HttpPost]
    public async Task<ActionResult<PartDto>> Create(
        PartInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new CreatePartCommand(input),
            cancellationToken
        );
        return result.Match<ActionResult<PartDto>>(
            part => CreatedAtAction(nameof(Get), new { id = part.Id }, part),
            errors => errors.ToProblem()
        );
    }

    /// <summary>Fetches parts from a vendor's catalog, without saving them.</summary>
    [HttpPost("lookup")]
    public async Task<ActionResult<List<PartLookupDto>>> LookUp(
        LookUpPartsQuery query,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(query, cancellationToken);
        return result.Match<ActionResult<List<PartLookupDto>>>(
            found => found,
            errors => errors.ToProblem()
        );
    }

    [HttpPost("import")]
    public async Task<ActionResult<List<PartDto>>> Import(
        ImportPartsCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<ActionResult<List<PartDto>>>(
            parts => parts,
            errors => errors.ToProblem()
        );
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PartDto>> Update(
        Guid id,
        PartInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new UpdatePartCommand(id, input),
            cancellationToken
        );
        return result.Match<ActionResult<PartDto>>(part => part, errors => errors.ToProblem());
    }

    /// <summary>Adds pieces to the stock or removes them, without touching the other details.</summary>
    [HttpPost("{id:guid}/stock")]
    public async Task<IActionResult> AdjustStock(
        Guid id,
        StockChangeInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new AdjustStockCommand(id, input.Change),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Sets the stock of several parts to what the user counted.</summary>
    [HttpPut("counts")]
    public async Task<IActionResult> Count(
        CountPartsCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Corrects the average cost of several parts, without touching their stock.</summary>
    [HttpPut("costs")]
    public async Task<IActionResult> CorrectCosts(
        CorrectCostsCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    /// <summary>Lists where projects use a part.</summary>
    [HttpGet("{id:guid}/uses")]
    public async Task<ActionResult<List<PartUseDto>>> ListUses(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListPartUsesQuery(id),
            cancellationToken
        );
        return result.Match<ActionResult<List<PartUseDto>>>(
            uses => uses,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Counts a part in units that are cut from what is bought, such as the pins of a strip.</summary>
    [HttpPut("{id:guid}/itemize")]
    public async Task<ActionResult<PartDto>> Itemize(
        Guid id,
        ItemizeInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new ItemizePartCommand(id, input),
            cancellationToken
        );
        return result.Match<ActionResult<PartDto>>(part => part, errors => errors.ToProblem());
    }

    /// <summary>Counts a part as it is bought again.</summary>
    [HttpDelete("{id:guid}/itemize")]
    public async Task<ActionResult<PartDto>> StopItemizing(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new StopItemizingPartCommand(id),
            cancellationToken
        );
        return result.Match<ActionResult<PartDto>>(part => part, errors => errors.ToProblem());
    }

    /// <summary>Lists what was paid for a part, newest first.</summary>
    [HttpGet("{id:guid}/purchases")]
    public async Task<ActionResult<List<PurchaseDto>>> ListPurchases(
        Guid id,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new ListPurchasesQuery(id),
            cancellationToken
        );
        return result.Match<ActionResult<List<PurchaseDto>>>(
            purchases => purchases,
            errors => errors.ToProblem()
        );
    }

    /// <summary>Adds pieces to the stock, and their price to the average cost.</summary>
    [HttpPost("{id:guid}/purchases")]
    public async Task<ActionResult<PartDto>> Buy(
        Guid id,
        PurchaseInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new BuyPartCommand(id, input),
            cancellationToken
        );
        return result.Match<ActionResult<PartDto>>(part => part, errors => errors.ToProblem());
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeletePartCommand(id),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }
}
