using ErrorOr;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Abstractions;

namespace Ppi.Application.Tests;

public sealed class DispatcherTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private readonly Dispatcher.Dispatcher _dispatcher = new(
        new ServiceCollection()
            .AddScoped<IQueryHandler<Double, int>, DoubleHandler>()
            .AddScoped<ICommandHandler<Open, string>, DoorHandler>()
            .AddScoped<ICommandHandler<Close, string>, DoorHandler>()
            .BuildServiceProvider()
    );

    [Fact]
    public async Task Sends_a_query_to_its_handler()
    {
        var result = await _dispatcher.DispatchQueryAsync(new Double(21), Cancel);

        Assert.Equal(42, result.Value);
    }

    [Fact]
    public async Task Sends_each_command_to_its_method_when_one_class_handles_several()
    {
        Assert.Equal("opened", (await _dispatcher.DispatchCommandAsync(new Open(), Cancel)).Value);
        Assert.Equal("closed", (await _dispatcher.DispatchCommandAsync(new Close(), Cancel)).Value);
    }

    [Fact]
    public async Task Returns_the_errors_of_the_handler()
    {
        var result = await _dispatcher.DispatchQueryAsync(new Double(-1), Cancel);

        Assert.Equal("Double.Negative", result.FirstError.Code);
    }

    [Fact]
    public async Task Returns_an_error_when_there_is_no_handler()
    {
        var query = await _dispatcher.DispatchQueryAsync(new UnhandledQuery(), Cancel);
        var command = await _dispatcher.DispatchCommandAsync(new UnhandledCommand(), Cancel);

        Assert.Equal(
            "No handler registered for query: UnhandledQuery",
            query.FirstError.Description
        );
        Assert.Equal(
            "No handler registered for command: UnhandledCommand",
            command.FirstError.Description
        );
    }

    private sealed record Double(int Value) : IQuery<int>;

    private sealed record Open : ICommand<string>;

    private sealed record Close : ICommand<string>;

    private sealed record UnhandledQuery : IQuery<int>;

    private sealed record UnhandledCommand : ICommand<int>;

    private sealed class DoubleHandler : IQueryHandler<Double, int>
    {
        public async Task<ErrorOr<int>> HandleAsync(Double query, CancellationToken ct)
        {
            await Task.Yield();
            return query.Value < 0 ? Error.Validation("Double.Negative") : query.Value * 2;
        }
    }

    private sealed class DoorHandler : ICommandHandler<Open, string>, ICommandHandler<Close, string>
    {
        public Task<ErrorOr<string>> HandleAsync(Open command, CancellationToken ct) =>
            Task.FromResult<ErrorOr<string>>("opened");

        public Task<ErrorOr<string>> HandleAsync(Close command, CancellationToken ct) =>
            Task.FromResult<ErrorOr<string>>("closed");
    }
}
