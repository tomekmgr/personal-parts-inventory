using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Abstractions;
using Ppi.Application.Dispatcher;
using Ppi.Application.Finished;
using Ppi.Application.Import;
using Ppi.Application.Projects;

namespace Ppi.Application.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, Dispatcher.Dispatcher>();

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ProjectLineWriter>();
        services.AddScoped<PartSources>();
        services.AddScoped<FinishedStock>();

        var assembly = typeof(ICommandHandler<,>).Assembly;

        services.Scan(scan =>
        {
            scan.FromAssemblies(assembly)
                .AddClasses(classes => classes.AssignableTo(typeof(ICommandHandler<,>)))
                .AsImplementedInterfaces()
                .WithScopedLifetime();
            scan.FromAssemblies(assembly)
                .AddClasses(classes => classes.AssignableTo(typeof(IQueryHandler<,>)))
                .AsImplementedInterfaces()
                .WithScopedLifetime();
        });

        return services;
    }
}
