using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Dashboard;
using Ppi.Application.Parts;
using Ppi.Application.Projects;

namespace Ppi.Api.Tests;

public sealed class DashboardApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Shows_what_to_order_for_a_plan()
    {
        var part = await PostAsync<PartDto>(
            "/api/parts",
            new PartInput
            {
                Name = $"Part {Guid.NewGuid():N}",
                QuantityInStock = 5,
                Vendors = [new() { VendorName = "Dashboard shop", Sku = "A-1" }],
            }
        );
        var project = await PostAsync<ProjectDto>(
            "/api/projects",
            new ProjectInput
            {
                Name = $"Project {Guid.NewGuid():N}",
                Lines =
                [
                    new() { Quantity = 2, PartId = part.Id },
                    new() { Quantity = 1, References = "J1" },
                ],
            }
        );

        Assert.Equal(HttpStatusCode.NoContent, await PlanAsync(project.Id, 4));

        var dashboard = await _client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Cancel);
        // Tests share a database, so others may have projects too.
        var shown = dashboard!.Projects.Single(p => p.Id == project.Id);
        Assert.Equal((4, 2L, 1), (shown.PlannedQuantity, shown.Buildable, shown.LinesWithoutPart));
        Assert.Equal(3, shown.Missing.Single().Missing);
        var order = dashboard.ToOrder.Single(o => o.Part.Id == part.Id);
        Assert.Equal((8L, 3L), (order.Needed, order.Missing));
        Assert.Equal("Dashboard shop", order.Part.Vendors.Single().VendorName);
    }

    [Fact]
    public async Task Refuses_a_wrong_plan()
    {
        var project = await PostAsync<ProjectDto>(
            "/api/projects",
            new ProjectInput { Name = $"Project {Guid.NewGuid():N}" }
        );

        Assert.Equal(HttpStatusCode.BadRequest, await PlanAsync(project.Id, -1));
        Assert.Equal(HttpStatusCode.BadRequest, await PlanAsync(project.Id, null));
        Assert.Equal(HttpStatusCode.NotFound, await PlanAsync(Guid.NewGuid(), 1));
    }

    private async Task<HttpStatusCode> PlanAsync(Guid id, int? quantity) =>
        (
            await _client.PutAsJsonAsync(
                $"/api/projects/{id}/plan",
                new ProjectPlanInput(quantity),
                Cancel
            )
        ).StatusCode;

    private async Task<T> PostAsync<T>(string url, object body)
    {
        var response = await _client.PostAsJsonAsync(url, body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }
}
