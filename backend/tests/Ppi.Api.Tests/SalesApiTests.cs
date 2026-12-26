using System.Net;
using System.Net.Http.Json;
using Ppi.Application.Dashboard;
using Ppi.Application.Finished;
using Ppi.Application.Projects;
using Ppi.Application.Sales;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class SalesApiTests(ApiFixture api)
{
    private static readonly SaleDetails Details = new(new(2024, 3, 5), 60m, "PLN", 10m, "Ann");

    private readonly HttpClient _client = api.CreateClient();

    // Tests share a database, so each one uses a name nobody else has.
    private readonly string _name = $"Sold {Guid.NewGuid():N}";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_sale_takes_boards_from_stock_and_removing_it_returns_them()
    {
        var project = await CreateProjectWithBoardsAsync();

        await SellAsync(new(project.Id, null, 2, Details));
        var sale = await FindAsync(2024);
        Assert.Equal((2, 60m, 10m, "Ann"), (sale!.Quantity, sale.UnitPrice, sale.Fee, sale.Note));
        Assert.Equal([new(40m, "PLN")], sale.Cost.Totals);
        // 2 x 60 without the fee and what the boards cost.
        Assert.Equal([new(70m, "PLN")], sale.Profit);
        Assert.Equal(1, await CountInStockAsync());
        Assert.Equal(1, await CountOnDashboardAsync(project.Id));

        await SellAsync(new(project.Id, null, 2, Details), HttpStatusCode.BadRequest);

        var url = $"/api/sales/{sale.Id}";
        var moved = Details with { SoldOn = new(2023, 1, 2), Fee = null };
        await ExpectAsync(HttpStatusCode.NoContent, _client.PutAsJsonAsync(url, moved, Cancel));
        Assert.Null(await FindAsync(2024));
        Assert.Equal([new(80m, "PLN")], (await FindAsync(2023))!.Profit);

        await ExpectAsync(HttpStatusCode.NoContent, _client.DeleteAsync(url, Cancel));
        await ExpectAsync(HttpStatusCode.NotFound, _client.DeleteAsync(url, Cancel));
        Assert.Null(await FindAsync(2023));
        Assert.Equal(3, await CountInStockAsync());
    }

    [Fact]
    public async Task Sales_outlive_the_project_and_its_last_boards_can_still_be_sold()
    {
        var project = await CreateProjectWithBoardsAsync();
        await SellAsync(new(project.Id, null, 1, Details));
        await ExpectAsync(
            HttpStatusCode.NoContent,
            _client.DeleteAsync($"/api/projects/{project.Id}", Cancel)
        );

        var sale = await FindAsync(2024);
        Assert.Null(sale!.ProjectId);
        Assert.Equal(1, sale.Quantity);

        await SellAsync(new(null, _name, 2, Details with { SoldOn = new(2022, 5, 6) }));
        Assert.Equal(2, (await FindAsync(2022))!.Quantity);
        Assert.Equal(0, await CountInStockAsync());
    }

    [Fact]
    public async Task A_sold_board_can_not_be_deleted()
    {
        var project = await CreateProjectWithBoardsAsync();
        var boards = await ListInStockAsync();
        await SellAsync(new(project.Id, null, 3, Details));

        await ExpectAsync(
            HttpStatusCode.Conflict,
            _client.DeleteAsync($"/api/finished-boards/{boards[0].Id}", Cancel)
        );
    }

    /// <summary>Creates a project with three boards that cost 20 PLN each.</summary>
    private async Task<ProjectDto> CreateProjectWithBoardsAsync()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/projects",
            new ProjectInput { Name = _name },
            Cancel
        );
        var project = (await response.Content.ReadFromJsonAsync<ProjectDto>(Cancel))!;
        await ExpectAsync(
            HttpStatusCode.NoContent,
            _client.PostAsJsonAsync(
                "/api/finished-boards",
                new FinishedBoardsInput(project.Id, 3, new(2024, 1, 2), 20m, "PLN"),
                Cancel
            )
        );
        return project;
    }

    private Task SellAsync(SaleInput sale, HttpStatusCode expected = HttpStatusCode.NoContent) =>
        ExpectAsync(expected, _client.PostAsJsonAsync("/api/sales", sale, Cancel));

    private async Task<SaleDto?> FindAsync(int year) =>
        (
            await _client.GetFromJsonAsync<SalesDto>($"/api/sales?year={year}", Cancel)
        )!.Entries.SingleOrDefault(s => s.ProjectName == _name);

    private async Task<List<FinishedBoardDto>> ListInStockAsync() =>
        [
            .. (
                await _client.GetFromJsonAsync<List<FinishedBoardDto>>(
                    "/api/finished-boards",
                    Cancel
                )
            )!.Where(b => b.ProjectName == _name),
        ];

    private async Task<int> CountInStockAsync() => (await ListInStockAsync()).Count;

    private async Task<int> CountOnDashboardAsync(Guid projectId) =>
        (await _client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Cancel))!
            .Projects.Single(p => p.Id == projectId)
            .Finished;

    private static async Task ExpectAsync(
        HttpStatusCode expected,
        Task<HttpResponseMessage> response
    ) => Assert.Equal(expected, (await response).StatusCode);
}
