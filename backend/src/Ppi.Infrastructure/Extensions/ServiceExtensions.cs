using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Abstractions;

namespace Ppi.Infrastructure.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddCqrsHandlers();
        services.AddDatabase();

        return services;
    }

    /// <summary>Brings the database schema up to date.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PpiDbContext>().Database.MigrateAsync();
    }

    private static IServiceCollection AddCqrsHandlers(this IServiceCollection services)
    {
        var assembly = typeof(ServiceExtensions).Assembly;
        services.Scan(scan =>
        {
            scan.FromAssemblies(assembly)
                .AddClasses(classes => classes.AssignableTo(typeof(IQueryHandler<,>)))
                .AsImplementedInterfaces()
                .WithScopedLifetime();
        });
        return services;
    }

    private static IServiceCollection AddDatabase(this IServiceCollection services)
    {
        services.AddDbContext<PpiDbContext>(
            (provider, options) =>
                options.UseNpgsql(
                    provider.GetRequiredService<IConfiguration>().GetConnectionString("Ppi")
                        ?? throw new InvalidOperationException(
                            "Set the ConnectionStrings:Ppi setting to a Postgres connection string."
                        )
                )
        );
        services.AddHealthChecks().AddDbContextCheck<PpiDbContext>("database");

        return services;
    }
}
