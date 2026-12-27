using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Assembly;
using Ppi.Application.Parts;
using Ppi.Application.Projects;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class ItemizeApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Itemizes_a_part_with_what_projects_and_runs_need()
    {
        var part = await SendAsync<PartDto>(
            HttpMethod.Post,
            "/api/parts",
            new PartInput { Name = $"Strip {Guid.NewGuid():N}", QuantityInStock = 3 }
        );
        var project = await SendAsync<ProjectDto>(
            HttpMethod.Post,
            "/api/projects",
            new ProjectInput
            {
                Name = $"Altimeter {Guid.NewGuid():N}",
                Lines =
                [
                    new()
                    {
                        References = "J1",
                        Quantity = 1,
                        PartId = part.Id,
                    },
                ],
            }
        );
        var run = await SendAsync<AssemblyRunDto>(
            HttpMethod.Post,
            "/api/assembly-runs",
            new AssemblyRunInput
            {
                ProjectId = project.Id,
                Boards = 2,
                Phases = [new("Bottom side", PhaseKind.Bottom)],
                Steps =
                [
                    new()
                    {
                        Phase = 0,
                        PartId = part.Id,
                        Quantity = 1,
                        References = "J1",
                    },
                ],
            }
        );
        var itemize = $"/api/parts/{part.Id}/itemize";

        var use = Assert.Single(
            await SendAsync<List<PartUseDto>>(HttpMethod.Get, $"/api/parts/{part.Id}/uses")
        );
        Assert.Equal(
            (project.Name, "J1", 1, 1),
            (use.ProjectName, use.References, use.Quantity, use.UnitsEach)
        );

        // Nothing is saved while one number is wrong.
        var wrong = await _client.PutAsJsonAsync(
            itemize,
            new ItemizeInput(40, "pins", [new(use.LineId, 41)]),
            Cancel
        );
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(
            1,
            (await SendAsync<PartDto>(HttpMethod.Get, $"/api/parts/{part.Id}")).PackSize
        );

        var itemized = await SendAsync<PartDto>(
            HttpMethod.Put,
            itemize,
            new ItemizeInput(40, "pins", [new(use.LineId, 6)])
        );
        Assert.Equal(
            (120, 40, "pins"),
            (itemized.QuantityInStock, itemized.PackSize, itemized.Unit)
        );
        var changed = await SendAsync<ProjectDto>(HttpMethod.Get, $"/api/projects/{project.Id}");
        Assert.Equal((1, 6), (changed.Lines[0].Quantity, changed.Lines[0].UnitsEach));
        var started = await SendAsync<AssemblyRunDto>(
            HttpMethod.Get,
            $"/api/assembly-runs/{run.Id}"
        );
        Assert.Equal(6, Assert.Single(started.Steps).UnitsEach);

        // The run counts on 40 pins, so that can't change. The name of the unit can.
        var resized = await _client.PutAsJsonAsync(itemize, new ItemizeInput(36, "pins"), Cancel);
        Assert.Equal(HttpStatusCode.Conflict, resized.StatusCode);
        var stopped = await _client.DeleteAsync(itemize, Cancel);
        Assert.Equal(HttpStatusCode.Conflict, stopped.StatusCode);
        await SendAsync<PartDto>(HttpMethod.Put, itemize, new ItemizeInput(40, "contacts"));

        await _client.DeleteAsync($"/api/assembly-runs/{run.Id}", Cancel);
        var whole = await SendAsync<PartDto>(HttpMethod.Delete, itemize);
        Assert.Equal((3, 1, null), (whole.QuantityInStock, whole.PackSize, whole.Unit));
        changed = await SendAsync<ProjectDto>(HttpMethod.Get, $"/api/projects/{project.Id}");
        Assert.Equal(1, changed.Lines[0].UnitsEach);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _client.SendAsync(request, Cancel);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }
}
