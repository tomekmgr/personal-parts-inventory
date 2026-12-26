using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Infrastructure;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Ppi.Api.Tests.ApiFixture))]

namespace Ppi.Api.Tests;

/// <summary>Runs the real API against a throwaway Postgres container.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(
        "postgres:18-alpine"
    ).Build();

    /// <summary>Answers instead of the real TME API.</summary>
    public FakeTme Tme { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();

        // Test classes run side by side. Without this, each could start its own app and migrate the database.
        StartServer();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Ppi", _postgres.GetConnectionString());
        builder.ConfigureServices(services =>
        {
            services.ConfigureHttpClientDefaults(http =>
                http.ConfigurePrimaryHttpMessageHandler(() => Tme)
            );
            // A query that loads several collections must say whether it is split.
            services.ConfigureDbContext<PpiDbContext>(options =>
                options.ConfigureWarnings(warnings =>
                    warnings.Throw(RelationalEventId.MultipleCollectionIncludeWarning)
                )
            );
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
