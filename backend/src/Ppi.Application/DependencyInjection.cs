using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Abstractions;
using Ppi.Application.Dispatcher;

namespace Ppi.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, Dispatcher.Dispatcher>();
        services.AddHandlersFrom(typeof(DependencyInjection).Assembly);
        return services;
    }

    /// <summary>Registers every command and query handler in the assembly, so new ones need no setup.</summary>
    public static IServiceCollection AddHandlersFrom(this IServiceCollection services, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }))
        {
            foreach (var handled in type.GetInterfaces().Where(IsHandler))
            {
                services.AddScoped(handled, type);
            }
        }

        return services;
    }

    private static bool IsHandler(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || type.GetGenericTypeDefinition() == typeof(IQueryHandler<,>));
}
