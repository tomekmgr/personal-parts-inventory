using Ppi.Application.Abstractions;
using ErrorOr;

namespace Ppi.Application.Dispatcher;

public sealed class Dispatcher(IServiceProvider provider) : IDispatcher
{
    public async Task<ErrorOr<TResult>> DispatchQueryAsync<TResult>(
        IQuery<TResult> query,
        CancellationToken cancellationToken = default
    )
    {
        Type queryType = query.GetType();
        Type handlerType = typeof(IQueryHandler<,>).MakeGenericType(queryType, typeof(TResult));

        var handler = provider.GetService(handlerType);
        if (handler == null)
        {
            return
            [
                Error.Unexpected(description: $"No handler registered for query: {queryType.Name}"),
            ];
        }

        var method = handlerType.GetMethod("HandleAsync");
        return await (Task<ErrorOr<TResult>>)method!.Invoke(handler, [query, cancellationToken])!;
    }

    public async Task<ErrorOr<TResult>> DispatchCommandAsync<TResult>(
        ICommand<TResult> command,
        CancellationToken cancellationToken = default
    )
    {
        Type commandType = command.GetType();
        Type handlerType = typeof(ICommandHandler<,>).MakeGenericType(commandType, typeof(TResult));

        var handler = provider.GetService(handlerType);
        if (handler == null)
        {
            return
            [
                Error.Unexpected(
                    description: $"No handler registered for command: {commandType.Name}"
                ),
            ];
        }

        var method = handlerType.GetMethod("HandleAsync");
        return await (Task<ErrorOr<TResult>>)method!.Invoke(handler, [command, cancellationToken])!;
    }
}
