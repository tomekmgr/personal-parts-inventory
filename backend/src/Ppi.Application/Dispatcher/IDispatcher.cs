using Ppi.Application.Abstractions;
using ErrorOr;

namespace Ppi.Application.Dispatcher;

public interface IDispatcher
{
    Task<ErrorOr<TResult>> DispatchQueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default
    );

    Task<ErrorOr<TResult>> DispatchCommandAsync<TResult>(
        ICommand<TResult> command,
        CancellationToken cancellationToken = default
    );
}
