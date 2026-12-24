using Ppi.Application.Abstractions;

namespace Ppi.Application.Vendors;

public class VendorService(IVendorRepository vendors)
{
    public async Task<IReadOnlyList<VendorDto>> ListAsync(CancellationToken cancellationToken)
    {
        var found = await vendors.ListAsync(cancellationToken);
        return [.. found.Select(v => new VendorDto(v.Id, v.Name))];
    }
}
