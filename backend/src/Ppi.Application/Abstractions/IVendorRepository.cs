using Ppi.Domain;

namespace Ppi.Application.Abstractions;

public interface IVendorRepository
{
    Task<IReadOnlyList<Vendor>> ListAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Vendor>> FindByNormalizedNamesAsync(
        IReadOnlyCollection<string> normalizedNames, CancellationToken cancellationToken);
}
