namespace Ppi.Domain.Repositories;

public interface IVendorRepository
{
    /// <summary>Finds the vendors that exist. Get the names from <see cref="Vendor.Normalize"/>.</summary>
    Task<List<Vendor>> FindByNormalizedNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken ct
    );
}
