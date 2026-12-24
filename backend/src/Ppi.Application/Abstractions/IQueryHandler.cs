using ErrorOr;

namespace Ppi.Application.Abstractions;

public interface IQueryHandler<in T, TResult>
    where T : IQuery<TResult>
{
    Task<ErrorOr<TResult>> HandleAsync(T query, CancellationToken ct);
}
