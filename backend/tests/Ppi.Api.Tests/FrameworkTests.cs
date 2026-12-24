using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Api.Controllers;
using Ppi.Domain;
using Ppi.Infrastructure;

namespace Ppi.Api.Tests;

public class FrameworkTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Status_reports_that_the_database_is_reachable()
    {
        var status = await _client.GetFromJsonAsync<StatusResponse>("/api/status", Cancel);

        Assert.True(status!.DatabaseReachable);
    }

    [Fact]
    public async Task Unknown_api_addresses_answer_404_with_a_json_problem()
    {
        var response = await _client.GetAsync("/api/nope", Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_part_with_several_vendors_is_stored_and_read_back()
    {
        var part = new Part { Id = Guid.CreateVersion7(), Name = "NE555 timer", QuantityInStock = 12 };
        foreach (var (position, name) in new[] { "Mouser", "TME" }.Index())
        {
            part.Vendors.Add(new PartVendor
            {
                Id = Guid.CreateVersion7(),
                Vendor = new Vendor { Id = Guid.CreateVersion7(), Name = name, NormalizedName = Vendor.Normalize(name) },
                UnitPrice = 0.4321m,
                Currency = "EUR",
                Position = position,
            });
        }

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PpiDbContext>();
            db.Parts.Add(part);
            await db.SaveChangesAsync(Cancel);
        }

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PpiDbContext>();
            var stored = await db.Parts.Include(p => p.Vendors).ThenInclude(v => v.Vendor)
                .SingleAsync(p => p.Id == part.Id, Cancel);

            Assert.Equal(12, stored.QuantityInStock);
            Assert.Equal(["Mouser", "TME"], stored.Vendors.OrderBy(v => v.Position).Select(v => v.Vendor.Name));
            Assert.All(stored.Vendors, v => Assert.Equal(0.4321m, v.UnitPrice));
        }
    }
}
