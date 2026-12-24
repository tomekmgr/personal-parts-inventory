using Microsoft.AspNetCore.Mvc;
using Ppi.Application.Vendors;

namespace Ppi.Api.Controllers;

[ApiController]
[Route("api/vendors")]
public class VendorsController(VendorService vendors) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VendorDto>>> List(CancellationToken cancellationToken) =>
        Ok(await vendors.ListAsync(cancellationToken));
}
