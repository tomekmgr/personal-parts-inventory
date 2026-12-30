namespace Ppi.Domain.Repositories;

public interface IVendorRepository
{
    /// <summary>
    /// Finds the vendors with these names, and adds those that don't exist yet. Adds them right away and not
    /// with the unit of work, so that two requests at the same time get the same vendor.
    /// </summary>
    Task<List<Vendor>> FindOrAddAsync(IReadOnlyCollection<Vendor> vendors, CancellationToken ct);
}
