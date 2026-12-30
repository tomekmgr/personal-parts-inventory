using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Ppi.Application.Abstractions;
using Ppi.Application.Import;
using Ppi.Domain.Repositories;
using Ppi.Infrastructure.Repositories;
using Ppi.Infrastructure.Tme;

namespace Ppi.Infrastructure.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddCqrsHandlers();
        services.AddDatabase();
        services.AddRepositories();
        services.AddTme();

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

    private static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IPartRepository, PartRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IAssemblyRunRepository, AssemblyRunRepository>();
        services.AddScoped<IFinishedBoardRepository, FinishedBoardRepository>();
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IPriceSettingsRepository, PriceSettingsRepository>();
        services.AddScoped<IPhaseSettingsRepository, PhaseSettingsRepository>();
        services.AddScoped<IVendorRepository, VendorRepository>();
        services.AddScoped<IReceivedBagRepository, ReceivedBagRepository>();
        services.AddScoped<IPurchaseRepository, PurchaseRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<ISaleRepository, SaleRepository>();

        return services;
    }

    private static IServiceCollection AddTme(this IServiceCollection services)
    {
        services.AddOptions<TmeOptions>().BindConfiguration(TmeOptions.Section);
        services.AddHttpClient<IPartSource, TmePartSource>(
            (provider, client) =>
            {
                client.BaseAddress = provider
                    .GetRequiredService<IOptions<TmeOptions>>()
                    .Value.BaseUrl;
                client.Timeout = TimeSpan.FromSeconds(20);
            }
        );

        return services;
    }
}
