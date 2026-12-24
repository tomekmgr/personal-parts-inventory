namespace Ppi.Application.Abstractions;

public interface IUnitOfWork
{
    /// <summary>Saves everything changed through the repositories, or nothing.</summary>
    /// <exception cref="ConflictException">Another request saved clashing data first.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
