using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Assembly;
using Ppi.Application.Dashboard;
using Ppi.Application.Parts;
using Ppi.Application.Projects;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class SubstitutesApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    /// <summary>Tests share a database, so each describes a part that no other test has.</summary>
    private readonly string _name = $"Capacitor: ceramic; 10uF; 16V; {Guid.NewGuid():N}";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Finds_similar_parts_and_uses_them_instead()
    {
        var needed = await CreatePartAsync(0);
        var similar = await CreatePartAsync(41);
        var project = await PostAsync<ProjectDto>(
            "/api/projects",
            new ProjectInput
            {
                Name = $"Project {Guid.NewGuid():N}",
                Lines = [new() { Quantity = 3, PartId = needed.Id }],
            }
        );

        var found = await GetAsync<List<PartDto>>(
            $"/api/parts/similar?name={Uri.EscapeDataString(_name)}&package=0603"
        );
        Assert.Equal([similar.Id, needed.Id], found.Select(p => p.Id));
        var dashboard = await GetAsync<DashboardDto>("/api/dashboard");
        Assert.Equal(
            similar.Id,
            dashboard.Similar.Single(s => s.Missing.Id == needed.Id).Similar.Id
        );

        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Put, Link(needed, similar));

        Assert.Equal(similar.Id, (await GetPartAsync(needed)).Substitutes.Single().Id);
        Assert.Equal(needed.Id, (await GetPartAsync(similar)).Substitutes.Single().Id);
        var line = (await GetAsync<ProjectDto>($"/api/projects/{project.Id}")).Lines.Single();
        Assert.Equal(41, line.Part!.Substitutes.Single().QuantityInStock);
        dashboard = await GetAsync<DashboardDto>("/api/dashboard");
        Assert.Equal(13, dashboard.Projects.Single(p => p.Id == project.Id).Buildable);
        Assert.DoesNotContain(dashboard.Similar, s => s.Missing.Id == needed.Id);
    }

    [Fact]
    public async Task Merges_and_takes_apart_groups()
    {
        var parts = new List<PartDto>();
        for (var i = 0; i < 4; i++)
        {
            parts.Add(await CreatePartAsync(i));
        }

        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Put, Link(parts[0], parts[1]));
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Put, Link(parts[2], parts[3]));
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Put, Link(parts[0], parts[3]));
        Assert.Equal(
            [parts[3].Id, parts[2].Id, parts[1].Id],
            (await GetPartAsync(parts[0])).Substitutes.Select(s => s.Id)
        );

        await ExpectAsync(
            HttpStatusCode.NoContent,
            HttpMethod.Delete,
            $"/api/parts/{parts[1].Id}/substitutes"
        );
        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/parts/{parts[2].Id}");
        Assert.Empty((await GetPartAsync(parts[1])).Substitutes);
        Assert.Equal(parts[3].Id, (await GetPartAsync(parts[0])).Substitutes.Single().Id);

        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Delete, $"/api/parts/{parts[3].Id}");
        Assert.Empty((await GetPartAsync(parts[0])).Substitutes);
    }

    [Fact]
    public async Task Refuses_wrong_substitutes()
    {
        var part = await CreatePartAsync(1);

        await ExpectAsync(HttpStatusCode.BadRequest, HttpMethod.Put, Link(part, part));
        await ExpectAsync(
            HttpStatusCode.NotFound,
            HttpMethod.Put,
            $"/api/parts/{part.Id}/substitutes/{Guid.NewGuid()}"
        );
        await ExpectAsync(
            HttpStatusCode.NotFound,
            HttpMethod.Delete,
            $"/api/parts/{Guid.NewGuid()}/substitutes"
        );
    }

    [Fact]
    public async Task Swaps_the_part_of_a_step_during_a_run()
    {
        var needed = await CreatePartAsync(2);
        var substitute = await CreatePartAsync(10);
        var project = await PostAsync<ProjectDto>(
            "/api/projects",
            new ProjectInput
            {
                Name = $"Project {Guid.NewGuid():N}",
                Lines = [new() { Quantity = 2, PartId = needed.Id }],
            }
        );
        var run = await PostAsync<AssemblyRunDto>(
            "/api/assembly-runs",
            new AssemblyRunInput
            {
                ProjectId = project.Id,
                Boards = 2,
                Phases = [new("Top side", PhaseKind.Top)],
                Steps =
                [
                    new()
                    {
                        Phase = 0,
                        PartId = needed.Id,
                        Quantity = 2,
                    },
                ],
            }
        );
        var step = run.Steps.Single().Id;
        var url = $"/api/assembly-runs/{run.Id}";
        var swap = new StepPartInput(substitute.Id);
        var refused = await _client.PutAsJsonAsync($"{url}/steps/{step}/part", swap, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);

        await ExpectAsync(HttpStatusCode.NoContent, HttpMethod.Put, Link(needed, substitute));
        await PlaceAsync("place", 1);
        var swapped = await _client.PutAsJsonAsync($"{url}/steps/{step}/part", swap, Cancel);
        var shown = await swapped.Content.ReadFromJsonAsync<AssemblyRunDto>(Cancel);
        Assert.Equal(substitute.Id, shown!.Steps.Single().Part!.Id);
        Assert.Equal(needed.Id, shown.Steps.Single().Part!.Substitutes.Single().Id);
        await PlaceAsync("place", 2);
        Assert.Equal((0, 8), await StockAsync());

        await PlaceAsync("unplace", 1);
        Assert.Equal((2, 8), await StockAsync());
        Assert.Equal(substitute.Id, (await GetAsync<AssemblyRunDto>(url)).Steps.Single().Part!.Id);

        async Task PlaceAsync(string action, int board)
        {
            var response = await _client.PostAsJsonAsync(
                $"{url}/{action}",
                new PlacementsInput([new(step, board)]),
                Cancel
            );
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        async Task<(int, int)> StockAsync() =>
            (
                (await GetPartAsync(needed)).QuantityInStock,
                (await GetPartAsync(substitute)).QuantityInStock
            );
    }

    private static string Link(PartDto part, PartDto substitute) =>
        $"/api/parts/{part.Id}/substitutes/{substitute.Id}";

    private Task<PartDto> CreatePartAsync(int stock) =>
        PostAsync<PartDto>(
            "/api/parts",
            new PartInput
            {
                Name = _name,
                Package = "0603",
                QuantityInStock = stock,
            }
        );

    private Task<PartDto> GetPartAsync(PartDto part) => GetAsync<PartDto>($"/api/parts/{part.Id}");

    private async Task ExpectAsync(HttpStatusCode status, HttpMethod method, string url) =>
        Assert.Equal(status, (await _client.SendAsync(new(method, url), Cancel)).StatusCode);

    private async Task<T> GetAsync<T>(string url) =>
        (await _client.GetFromJsonAsync<T>(url, Cancel))!;

    private async Task<T> PostAsync<T>(string url, object body)
    {
        var response = await _client.PostAsJsonAsync(url, body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }
}
