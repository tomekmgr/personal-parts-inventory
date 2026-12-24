namespace Ppi.Application.Status;

public interface IDatabaseProbe
{
    Task<bool> IsReachableAsync(CancellationToken ct);
}
