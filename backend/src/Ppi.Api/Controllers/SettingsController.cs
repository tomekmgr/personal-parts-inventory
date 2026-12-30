using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Dispatcher;
using Ppi.Application.Settings;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/settings")]
public sealed class SettingsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("vendor-keys/{vendor}")]
    public async Task<ActionResult<VendorKeyDto>> GetVendorKey(
        string vendor,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetVendorKeyQuery(vendor),
            cancellationToken
        );
        return result.Match<ActionResult<VendorKeyDto>>(key => key, errors => errors.ToProblem());
    }

    [HttpPut("vendor-keys/{vendor}")]
    public async Task<ActionResult<VendorKeyDto>> SaveVendorKey(
        string vendor,
        VendorKeyInput input,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new SaveVendorKeyCommand(vendor, input.Token, input.Secret),
            cancellationToken
        );
        return result.Match<ActionResult<VendorKeyDto>>(key => key, errors => errors.ToProblem());
    }

    [HttpDelete("vendor-keys/{vendor}")]
    public async Task<IActionResult> DeleteVendorKey(
        string vendor,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(
            new DeleteVendorKeyCommand(vendor),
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

    [HttpGet("phases")]
    public async Task<ActionResult<PhaseSettingsDto>> GetPhases(CancellationToken cancellationToken)
    {
        var result = await dispatcher.DispatchQueryAsync(
            new GetPhaseSettingsQuery(),
            cancellationToken
        );
        return result.Match<ActionResult<PhaseSettingsDto>>(
            settings => settings,
            errors => errors.ToProblem()
        );
    }

    [HttpPut("phases")]
    public async Task<ActionResult<PhaseSettingsDto>> SavePhases(
        SavePhaseSettingsCommand command,
        CancellationToken cancellationToken
    )
    {
        var result = await dispatcher.DispatchCommandAsync(command, cancellationToken);
        return result.Match<ActionResult<PhaseSettingsDto>>(
            settings => settings,
            errors => errors.ToProblem()
        );
    }
}
