using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Abstractions;
using Ppi.Infrastructure.Repositories;

namespace Ppi.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<PpiDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<IConfiguration>().GetConnectionString("Ppi")
                ?? throw new InvalidOperationException("Set the ConnectionStrings:Ppi setting to a Postgres connection string.")));
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<PpiDbContext>());
        services.AddScoped<IPartRepository, PartRepository>();
        services.AddScoped<IVendorRepository, VendorRepository>();
        return services;
    }

    /// <summary>Brings the database schema up to date.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PpiDbContext>().Database.MigrateAsync();
    }
}
