using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Ppi.Application.Assembly;
using Ppi.Application.Dashboard;
using Ppi.Application.Finished;
using Ppi.Application.Projects;
using Ppi.Domain;
using Ppi.Infrastructure;

namespace Ppi.Api.Tests;

public sealed class FinishedBoardsApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Finishing_a_board_puts_it_in_stock_and_reopening_takes_it_out()
    {
        var (project, run) = await StartAsync(boards: 2);
        var check = $"phases/{run.Phases[1].Id}/boards";
        await SendAsync(HttpMethod.Post, run, "place", Placements(run, 1, 2));
        Assert.Empty(await ListAsync(project));

        await SendAsync(HttpMethod.Put, run, $"{check}/1", new CheckInput(true));
        await SendAsync(HttpMethod.Put, run, $"{check}/2", new CheckInput(true));
        var boards = await ListAsync(project);
        Assert.Equal([1, 2], boards.Select(b => b.BoardNumber));
        Assert.All(boards, b => Assert.Equal([new(5m, "PLN")], b.Cost.Totals));
        Assert.Equal(2, await CountOnDashboardAsync(project));

        // Board 1 is given away, so it stays as it is. Board 2 isn't finished any more.
        await ExpectAsync(
            HttpStatusCode.NoContent,
            _client.PutAsJsonAsync(
                $"/api/finished-boards/{boards[0].Id}/leave",
                new LeaveInput(LeaveReason.GivenAway, new(2026, 1, 2), "Ann"),
                Cancel
            )
        );
        await SendAsync(HttpMethod.Post, run, "unplace", Placements(run, 1, 2));
        var left = Assert.Single(await ListAsync(project));
        Assert.Equal(new(new(2026, 1, 2), LeaveReason.GivenAway, "Ann"), left.Left);
        Assert.Equal(0, await CountOnDashboardAsync(project));

        await SendAsync(HttpMethod.Post, run, "place", Placements(run, 1, 2));
        Assert.Equal(2, (await ListAsync(project)).Count);
        await ExpectAsync(
            HttpStatusCode.NoContent,
            _client.DeleteAsync($"/api/finished-boards/{left.Id}/leave", Cancel)
        );
        Assert.Equal(2, await CountOnDashboardAsync(project));
    }

    [Fact]
    public async Task Boards_from_before_are_added_when_asked_and_only_once()
    {
        var (project, run) = await StartAsync(boards: 2);
        await SendAsync(HttpMethod.Post, run, "place", Placements(run, 1));
        await SendAsync(
            HttpMethod.Put,
            run,
            $"phases/{run.Phases[1].Id}/boards/1",
            new CheckInput(true)
        );
        // As if the app hadn't kept finished boards back then.
        await using (var scope = api.Services.CreateAsyncScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<PpiDbContext>()
                .FinishedBoards.Where(b => b.RunId == run.Id)
                .ExecuteDeleteAsync(Cancel);
        }

        Assert.Equal((1, 1), await FinishedAsync(run));
        for (var i = 0; i < 2; i++)
        {
            await ExpectAsync(
                HttpStatusCode.NoContent,
                _client.PostAsync($"/api/assembly-runs/{run.Id}/finished-boards", null, Cancel)
            );
        }

        Assert.Equal((1, 0), await FinishedAsync(run));
        Assert.Equal(1, Assert.Single(await ListAsync(project)).BoardNumber);
    }

    [Fact]
    public async Task Boards_outlive_their_run_and_project()
    {
        var (project, run) = await StartAsync(boards: 1);
        await SendAsync(HttpMethod.Post, run, "place", Placements(run, 1));
        await SendAsync(
            HttpMethod.Put,
            run,
            $"phases/{run.Phases[1].Id}/boards/1",
            new CheckInput(true)
        );
        await ExpectAsync(
            HttpStatusCode.NoContent,
            _client.PostAsJsonAsync(
                "/api/finished-boards",
                new FinishedBoardsInput(project.Id, 2, new(2026, 1, 2), 12.5m, "PLN"),
                Cancel
            )
        );

        await _client.DeleteAsync($"/api/assembly-runs/{run.Id}", Cancel);
        await _client.DeleteAsync($"/api/projects/{project.Id}", Cancel);

        var boards = await ListAsync(project);
        Assert.Equal([5m, 12.5m, 12.5m], boards.Select(b => b.Cost.Totals[0].Amount).Order());
        Assert.All(boards, b => Assert.Null(b.ProjectId));
        Assert.All(boards, b => Assert.Null(b.RunId));

        var url = $"/api/finished-boards/{boards[0].Id}";
        await ExpectAsync(HttpStatusCode.NoContent, _client.DeleteAsync(url, Cancel));
        await ExpectAsync(HttpStatusCode.NotFound, _client.DeleteAsync(url, Cancel));
        Assert.Equal(2, (await ListAsync(project)).Count);
    }

    private async Task<(ProjectDto Project, AssemblyRunDto Run)> StartAsync(int boards)
    {
        var project = await PostAsync<ProjectDto>(
            "/api/projects",
            new ProjectInput
            {
                Name = $"Project {Guid.NewGuid():N}",
                FixedCosts = [new("Cables", 5m, "PLN")],
            }
        );
        var run = await PostAsync<AssemblyRunDto>(
            "/api/assembly-runs",
            new AssemblyRunInput
            {
                ProjectId = project.Id,
                Boards = boards,
                Phases = [new("Top side", PhaseKind.Top), new("Test", PhaseKind.Test)],
                Steps =
                [
                    new()
                    {
                        Phase = 0,
                        References = "C1",
                        Quantity = 1,
                    },
                ],
            }
        );
        return (project, run);
    }

    private static PlacementsInput Placements(AssemblyRunDto run, params int[] boards) =>
        new([.. boards.Select(b => new PlacementInput(run.Steps[0].Id, b))]);

    private async Task<List<FinishedBoardDto>> ListAsync(ProjectDto project) =>
        [
            .. (
                await _client.GetFromJsonAsync<List<FinishedBoardDto>>(
                    "/api/finished-boards",
                    Cancel
                )
            )!.Where(b => b.ProjectName == project.Name),
        ];

    private async Task<int> CountOnDashboardAsync(ProjectDto project) =>
        (await _client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Cancel))!
            .Projects.Single(p => p.Id == project.Id)
            .Finished;

    private async Task<(int, int)> FinishedAsync(AssemblyRunDto run)
    {
        var runs = await _client.GetFromJsonAsync<List<AssemblyRunSummaryDto>>(
            "/api/assembly-runs",
            Cancel
        );
        var summary = runs!.Single(r => r.Id == run.Id);
        return (summary.Finished, summary.NotInStock);
    }

    private Task SendAsync(HttpMethod method, AssemblyRunDto run, string action, object body) =>
        ExpectAsync(
            HttpStatusCode.OK,
            _client.SendAsync(
                new(method, $"/api/assembly-runs/{run.Id}/{action}")
                {
                    Content = JsonContent.Create(body, body.GetType()),
                },
                Cancel
            )
        );

    private static async Task ExpectAsync(
        HttpStatusCode expected,
        Task<HttpResponseMessage> response
    ) => Assert.Equal(expected, (await response).StatusCode);

    private async Task<T> PostAsync<T>(string url, object body)
    {
        var response = await _client.PostAsJsonAsync(url, body, Cancel);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }
}
