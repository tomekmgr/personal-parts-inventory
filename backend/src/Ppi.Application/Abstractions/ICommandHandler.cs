using ErrorOr;

namespace Ppi.Application.Abstractions;

public interface ICommandHandler<T, TResult>
    where T : ICommand<TResult>
{
    Task<ErrorOr<TResult>> HandleAsync(T command, CancellationToken ct);
}
