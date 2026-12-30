using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Assembly;
using Ppi.Application.Dashboard;
using Ppi.Application.Parts;
using Ppi.Application.Projects;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class AssemblyRunsApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Builds_boards_and_keeps_the_stock_up_to_date()
    {
        var (part, project, run) = await StartAsync(stock: 10, boards: 2);
        var (top, bottom) = (run.Steps[0], run.Steps[1]);
        Assert.Contains("\"kind\":\"Top\"", await RawAsync(run.Id));
        Assert.Equal(
            0,
            (await GetAsync<ProjectDto>($"/api/projects/{project.Id}")).PlannedQuantity
        );

        // The whole first board in one go.
        run = await SendAsync(HttpMethod.Post, run.Id, "place", Placements((top, 1), (bottom, 1)));
        Assert.Equal([1], run.Steps[0].PlacedOn);
        Assert.Equal(7, run.Steps[0].Part!.QuantityInStock);
        Assert.Equal((2, 0, 0), await CountsAsync(run.Id));
        foreach (var phase in new[] { run.Phases[1], run.Phases[3] })
        {
            run = await SendAsync(
                HttpMethod.Put,
                run.Id,
                $"phases/{phase.Id}/boards/1",
                new CheckInput(true)
            );
        }

        Assert.Equal((2, 1, 0), await CountsAsync(run.Id));

        run = await SendAsync(HttpMethod.Post, run.Id, "unplace", Placements((bottom, 1)));
        Assert.Equal(8, run.Steps[0].Part!.QuantityInStock);
        Assert.Equal((2, 0, 0), await CountsAsync(run.Id));

        var dashboard = await GetAsync<DashboardDto>("/api/dashboard");
        // 8 in stock, and the run still needs 2 + 1 + 1.
        Assert.Equal(1, dashboard.Projects.Single(p => p.Id == project.Id).Buildable);

        run = await SendAsync(
            HttpMethod.Put,
            run.Id,
            $"phases/{run.Phases[1].Id}/boards/2",
            new CheckInput(false)
        );
        Assert.Equal([new(1, true), new(2, false)], run.Phases[1].Checks);
        Assert.True(run.Boards[1].IsSetAside);
        Assert.Equal((2, 0, 1), await CountsAsync(run.Id));
        var refused = await _client.PostAsJsonAsync(
            $"/api/assembly-runs/{run.Id}/place",
            Placements((top, 2)),
            Cancel
        );
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);

        Assert.Equal(8, (await GetAsync<PartDto>($"/api/parts/{part.Id}")).QuantityInStock);
    }

    [Fact]
    public async Task Keeps_what_the_placed_parts_cost()
    {
        var (part, _, run) = await StartAsync(stock: 10, boards: 2);
        var (top, bottom) = (run.Steps[0], run.Steps[1]);
        Assert.Equal(2, run.ExpectedCost.WithoutPrice);
        run = await SendAsync(HttpMethod.Post, run.Id, "place", Placements((bottom, 1)));
        Assert.Empty(run.Cost.Totals);
        Assert.Equal(1, run.Cost.WithoutPrice);

        // A vendor's price is only an estimate. The stock of 9 counts at 0.50, and the 9 new pieces at 0.10.
        var priced = await _client.PutAsJsonAsync(
            $"/api/parts/{part.Id}",
            new PartInput
            {
                Name = part.Name,
                QuantityInStock = 9,
                Vendors =
                [
                    new()
                    {
                        VendorName = "Mouser",
                        UnitPrice = 0.5m,
                        Currency = "EUR",
                    },
                ],
            },
            Cancel
        );
        priced.EnsureSuccessStatusCode();
        run = await SendAsync(HttpMethod.Post, run.Id, "place", Placements((top, 1)));
        Assert.Equal([new(1m, "EUR")], run.Cost.Totals);
        Assert.True(run.Cost.IsEstimated);
        // Two more pieces on board 2 for the top side, and one for the bottom side.
        Assert.Equal([new(2.5m, "EUR")], run.ExpectedCost.Totals);
        await SendAsync(HttpMethod.Post, run.Id, "unplace", Placements((top, 1)));

        var bought = await _client.PostAsJsonAsync(
            $"/api/parts/{part.Id}/purchases",
            new PurchaseInput(9, 0.1m, "EUR"),
            Cancel
        );
        Assert.Equal(0.3m, (await bought.Content.ReadFromJsonAsync<PartDto>(Cancel))!.AverageCost);
        await SendAsync(HttpMethod.Post, run.Id, "place", Placements((top, 1)));

        // Later prices don't change what the run cost.
        await _client.PostAsJsonAsync(
            $"/api/parts/{part.Id}/purchases",
            new PurchaseInput(100, 9m, "EUR"),
            Cancel
        );
        run = await GetAsync<AssemblyRunDto>($"/api/assembly-runs/{run.Id}");
        Assert.Equal([new(0.6m, "EUR")], run.Cost.Totals);
        Assert.Equal([new(0.6m, "EUR")], run.Boards[0].Cost.Totals);
        Assert.Empty(run.Boards[1].Cost.Totals);
        var listed = (await GetAsync<List<AssemblyRunSummaryDto>>("/api/assembly-runs")).Single(r =>
            r.Id == run.Id
        );
        Assert.Equal([new(0.6m, "EUR")], listed.Cost.Totals);
        Assert.True(listed.ExpectedCost.Totals[0].Amount > 0.6m);
        Assert.Equal(run.ExpectedCost.Totals, listed.ExpectedCost.Totals);
        run = await SendAsync(
            HttpMethod.Put,
            run.Id,
            $"phases/{run.Phases[1].Id}/boards/2",
            new CheckInput(false)
        );
        Assert.Equal([new(0.6m, "EUR")], run.ExpectedCost.Totals);
        Assert.Equal((true, 1), (listed.Cost.IsEstimated, listed.Cost.WithoutPrice));

        var wrong = await _client.PostAsJsonAsync(
            $"/api/parts/{part.Id}/purchases",
            new PurchaseInput(1, 1m, "PLN"),
            Cancel
        );
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
    }

    [Fact]
    public async Task Saves_a_new_mount_order()
    {
        var (_, _, run) = await StartAsync(stock: 1, boards: 1);

        await SendAsync(
            HttpMethod.Put,
            run.Id,
            "order",
            new MountOrderInput([
                new(run.Steps[1].Id, run.Phases[0].Id),
                new(run.Steps[0].Id, run.Phases[2].Id),
            ])
        );

        var saved = await GetAsync<AssemblyRunDto>($"/api/assembly-runs/{run.Id}");
        Assert.Equal(["C3", "C1, C2"], saved.Steps.Select(s => s.References));
        Assert.Equal([run.Phases[0].Id, run.Phases[2].Id], saved.Steps.Select(s => s.PhaseId));
    }

    [Fact]
    public async Task Deleting_keeps_what_was_placed_out_of_stock()
    {
        var (part, project, run) = await StartAsync(stock: 10, boards: 1);
        await SendAsync(HttpMethod.Post, run.Id, "place", Placements((run.Steps[0], 1)));

        // The step outlives its part, once the project doesn't need the part any more.
        await _client.PutAsJsonAsync(
            $"/api/projects/{project.Id}",
            new ProjectInput { Name = project.Name },
            Cancel
        );
        Assert.Equal(8, (await GetAsync<PartDto>($"/api/parts/{part.Id}")).QuantityInStock);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await _client.DeleteAsync($"/api/parts/{part.Id}", Cancel)).StatusCode
        );
        run = await GetAsync<AssemblyRunDto>($"/api/assembly-runs/{run.Id}");
        Assert.Null(run.Steps[0].Part);
        Assert.Equal(part.Name, run.Steps[0].Name);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await _client.DeleteAsync($"/api/assembly-runs/{run.Id}", Cancel)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await _client.GetAsync($"/api/assembly-runs/{run.Id}", Cancel)).StatusCode
        );
    }

    [Fact]
    public async Task Keeps_the_picture_of_the_board()
    {
        var (_, _, run) = await StartAsync(stock: 1, boards: 1);
        var url = $"/api/assembly-runs/{run.Id}/drawing";
        Assert.Null((await GetAsync<DrawingDto>(url)).Data);

        foreach (var data in new[] { "first", "second" })
        {
            var saved = await _client.PutAsJsonAsync(url, new DrawingInput(data), Cancel);
            Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
            Assert.Equal(data, (await GetAsync<DrawingDto>(url)).Data);
        }

        var empty = await _client.PutAsJsonAsync(url, new DrawingInput(" "), Cancel);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var unknown = await _client.PutAsJsonAsync(
            $"/api/assembly-runs/{Guid.NewGuid()}/drawing",
            new DrawingInput("x"),
            Cancel
        );
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await _client.DeleteAsync($"/api/assembly-runs/{run.Id}", Cancel)).StatusCode
        );
    }

    [Fact]
    public async Task Saves_the_flow_of_a_run_to_its_project()
    {
        var (_, project, run) = await StartAsync(stock: 1, boards: 1);
        var url = $"/api/projects/{project.Id}";
        var saveUrl = $"/api/assembly-runs/{run.Id}/save-to-project";
        Assert.Null((await GetAsync<ProjectDto>(url)).Flow);

        // The first time without a picture, and then twice with one.
        foreach (var data in new[] { null, "first", "second" })
        {
            if (data is not null)
            {
                await _client.PutAsJsonAsync(
                    $"/api/assembly-runs/{run.Id}/drawing",
                    new DrawingInput(data),
                    Cancel
                );
            }

            var saved = await _client.PostAsync(saveUrl, null, Cancel);
            Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
            Assert.Equal(data, (await GetAsync<DrawingDto>($"{url}/drawing")).Data);
        }

        // Moves C3 to the front, without saving that to the project.
        await SendAsync(
            HttpMethod.Put,
            run.Id,
            "order",
            new MountOrderInput([
                new(run.Steps[1].Id, run.Phases[3].Id),
                new(run.Steps[0].Id, run.Phases[0].Id),
            ])
        );
        await _client.DeleteAsync($"/api/assembly-runs/{run.Id}", Cancel);
        var kept = await GetAsync<ProjectDto>(url);
        Assert.Equal(run.Phases.Select(p => p.Name), kept.Phases.Select(p => p.Name));
        Assert.Equal(run.Phases.Select(p => p.Kind), kept.Flow!.Phases.Select(p => p.Kind));
        Assert.Equal(
            [(0, "C1, C2"), (2, "C3")],
            kept.Flow.Steps.Select(s => (s.Phase, s.References!))
        );
        Assert.Equal("second", (await GetAsync<DrawingDto>($"{url}/drawing")).Data);

        var gone = await _client.PostAsync(saveUrl, null, Cancel);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);

        // Other phases keep the order. Removing them all removes it, and the picture.
        var input = new ProjectInput { Name = kept.Name, Phases = [new("Front", PhaseKind.Top)] };
        await _client.PutAsJsonAsync(url, input, Cancel);
        Assert.Equal(2, (await GetAsync<ProjectDto>(url)).Flow!.Steps.Count);
        await _client.PutAsJsonAsync(url, input with { Phases = [] }, Cancel);
        Assert.Null((await GetAsync<ProjectDto>(url)).Flow);
        Assert.Null((await GetAsync<DrawingDto>($"{url}/drawing")).Data);
    }

    [Fact]
    public async Task Changes_the_phases_of_a_run()
    {
        var (_, project, run) = await StartAsync(stock: 10, boards: 1);
        var (top, test, bottom, pack) = (
            run.Phases[0],
            run.Phases[1],
            run.Phases[2],
            run.Phases[3]
        );
        await SendAsync(HttpMethod.Post, run.Id, "place", Placements((run.Steps[1], 1)));
        await SendAsync(
            HttpMethod.Put,
            run.Id,
            $"phases/{test.Id}/boards/1",
            new CheckInput(false)
        );

        // Bottom side and the failed test go away. A new phase takes the steps.
        run = await SendAsync(
            HttpMethod.Put,
            run.Id,
            "phases",
            new PhasesInput([
                new(null, "Second pass", PhaseKind.Bottom, [bottom.Id]),
                new(top.Id, "Front", null),
                new(pack.Id, pack.Name, null),
            ])
        );
        Assert.Equal(["Second pass", "Front", "Package"], run.Phases.Select(p => p.Name));
        Assert.Equal([run.Phases[1].Id, run.Phases[0].Id], run.Steps.Select(s => s.PhaseId));
        Assert.Equal([1], run.Steps[1].PlacedOn);
        Assert.False(run.Boards[0].IsSetAside);
        var kept = await GetAsync<AssemblyRunDto>($"/api/assembly-runs/{run.Id}");
        Assert.Equal(run.Phases.Select(p => p.Id), kept.Phases.Select(p => p.Id));
        Assert.Equal(run.Steps.Select(s => s.PhaseId), kept.Steps.Select(s => s.PhaseId));

        // Another phase opens a finished board again.
        await SendAsync(HttpMethod.Post, run.Id, "place", Placements((run.Steps[0], 1)));
        await SendAsync(HttpMethod.Put, run.Id, $"phases/{pack.Id}/boards/1", new CheckInput(true));
        Assert.Equal((1, 1, 0), await CountsAsync(run.Id));
        await SendAsync(
            HttpMethod.Put,
            run.Id,
            "phases",
            new PhasesInput([
                .. run.Phases.Select(p => new PhaseChangeInput(p.Id, p.Name, null)),
                new(null, "Test", PhaseKind.Test),
            ])
        );
        Assert.Equal((1, 0, 0), await CountsAsync(run.Id));

        await _client.PostAsync($"/api/assembly-runs/{run.Id}/save-to-project", null, Cancel);
        var saved = await GetAsync<ProjectDto>($"/api/projects/{project.Id}");
        Assert.Equal(["Second pass", "Front", "Package", "Test"], saved.Phases.Select(p => p.Name));
        Assert.Equal([1, 0], saved.Flow!.Steps.Select(s => s.Phase));
    }

    [Fact]
    public async Task Adjusts_the_stock_of_a_part()
    {
        var part = await PostAsync<PartDto>(
            "/api/parts",
            new PartInput { Name = $"Part {Guid.NewGuid():N}", QuantityInStock = 1 }
        );
        var url = $"/api/parts/{part.Id}/stock";

        var lost = await _client.PostAsJsonAsync(url, new StockChangeInput(-1), Cancel);
        var tooMany = await _client.PostAsJsonAsync(url, new StockChangeInput(-1), Cancel);

        Assert.Equal(HttpStatusCode.NoContent, lost.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }

    private async Task<(PartDto Part, ProjectDto Project, AssemblyRunDto Run)> StartAsync(
        int stock,
        int boards
    )
    {
        var part = await PostAsync<PartDto>(
            "/api/parts",
            new PartInput { Name = $"Part {Guid.NewGuid():N}", QuantityInStock = stock }
        );
        var project = await PostAsync<ProjectDto>(
            "/api/projects",
            new ProjectInput
            {
                Name = $"Project {Guid.NewGuid():N}",
                Lines =
                [
                    new()
                    {
                        Quantity = 3,
                        PartId = part.Id,
                        References = "C1,C2,C3",
                    },
                ],
            }
        );
        await _client.PutAsJsonAsync(
            $"/api/projects/{project.Id}/plan",
            new ProjectPlanInput(1),
            Cancel
        );
        var run = await PostAsync<AssemblyRunDto>(
            "/api/assembly-runs",
            new AssemblyRunInput
            {
                ProjectId = project.Id,
                Boards = boards,
                Phases =
                [
                    new("Top side", PhaseKind.Top),
                    new("Test", PhaseKind.Test),
                    new("Bottom side", PhaseKind.Bottom),
                    new("Package", PhaseKind.Other),
                ],
                Steps =
                [
                    new()
                    {
                        Phase = 0,
                        PartId = part.Id,
                        References = "C1, C2",
                        Quantity = 2,
                    },
                    new()
                    {
                        Phase = 2,
                        PartId = part.Id,
                        References = "C3",
                        Quantity = 1,
                    },
                ],
            }
        );
        return (part, project, run);
    }

    private static PlacementsInput Placements(params (AssemblyStepDto Step, int Board)[] done) =>
        new([.. done.Select(d => new PlacementInput(d.Step.Id, d.Board))]);

    private async Task<(int, int, int)> CountsAsync(Guid id)
    {
        var runs = await GetAsync<List<AssemblyRunSummaryDto>>("/api/assembly-runs");
        var run = runs.Single(r => r.Id == id);
        return (run.Boards, run.Finished, run.SetAside);
    }

    private Task<string> RawAsync(Guid id) =>
        _client.GetStringAsync($"/api/assembly-runs/{id}", Cancel);

    private async Task<T> GetAsync<T>(string url) =>
        (await _client.GetFromJsonAsync<T>(url, Cancel))!;

    private async Task<AssemblyRunDto> SendAsync(
        HttpMethod method,
        Guid id,
        string action,
        object body
    )
    {
        var response = await _client.SendAsync(
            new(method, $"/api/assembly-runs/{id}/{action}")
            {
                Content = JsonContent.Create(body, body.GetType()),
            },
            Cancel
        );
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AssemblyRunDto>(Cancel))!;
    }

    private async Task<T> PostAsync<T>(string url, object body)
    {
        var response = await _client.PostAsJsonAsync(url, body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }
}
