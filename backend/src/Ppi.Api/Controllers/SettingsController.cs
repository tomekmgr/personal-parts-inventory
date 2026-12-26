using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Settings;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/settings")]
public sealed class SettingsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("tme-key")]
    public async Task<ActionResult<TmeKeyDto>> GetTmeKey(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(new GetTmeKeyQuery(), cancellationToken);
        return result.Match<ActionResult<TmeKeyDto>>(key => key, errors => errors.ToProblem());
    }

    [HttpPut("tme-key")]
    public async Task<ActionResult<TmeKeyDto>> SaveTmeKey(
        SaveTmeKeyCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<ActionResult<TmeKeyDto>>(key => key, errors => errors.ToProblem());
    }

    [HttpDelete("tme-key")]
    public async Task<IActionResult> DeleteTmeKey(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteTmeKeyCommand(),
            cancellationToken
        );
        return result.Match<IActionResult>(_ => NoContent(), errors => errors.ToProblem());
    }

    [HttpGet("prices")]
    public async Task<ActionResult<PriceSettingsDto>> GetPrices(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetPriceSettingsQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<PriceSettingsDto>>(
            settings => settings,
            errors => errors.ToProblem()
        );
    }

    [HttpPut("prices")]
    public async Task<ActionResult<PriceSettingsDto>> SavePrices(
        SavePriceSettingsCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<ActionResult<PriceSettingsDto>>(
            settings => settings,
            errors => errors.ToProblem()
        );
    }
}
