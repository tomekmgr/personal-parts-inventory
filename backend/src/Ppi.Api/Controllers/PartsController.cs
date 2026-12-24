using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Parts;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/parts")]
public class PartsController(PartService parts) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PartDto>>> Search(string? search, CancellationToken cancellationToken) =>
        Ok(await parts.SearchAsync(search, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PartDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await parts.GetAsync(id, cancellationToken) is { } part ? part : NotFound();

    [HttpPost]
    public async Task<ActionResult<PartDto>> Create(PartInput input, CancellationToken cancellationToken)
    {
        var part = await parts.CreateAsync(input, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = part.Id }, part);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PartDto>> Update(Guid id, PartInput input, CancellationToken cancellationToken) =>
        await parts.UpdateAsync(id, input, cancellationToken) is { } part ? part : NotFound();

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        await parts.DeleteAsync(id, cancellationToken) ? NoContent() : NotFound();
}
