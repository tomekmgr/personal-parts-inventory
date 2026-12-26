using System.Net.Http.Json;
using Ppi.Application.Assembly;
using Ppi.Application.Balance;
using Ppi.Application.Finished;
using Ppi.Application.Projects;
using Ppi.Application.Sales;
using Ppi.Domain;

namespace Ppi.Api.Tests;

public sealed class BalanceApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Counts_sales_and_spending_in_their_own_month()
    {
        // Tests share a database, so this one uses a currency nobody else has.
        const string currency = "XBA";
        var name = $"Balance {Guid.NewGuid():N}";
        var created = await PostAsync("/api/projects", new ProjectInput { Name = name });
        var project = (await created.Content.ReadFromJsonAsync<ProjectDto>(Cancel))!;
        await PostAsync(
            "/api/finished-boards",
            new FinishedBoardsInput(project.Id, 3, new(2021, 1, 2), 20m, currency)
        );
        await PostAsync(
            "/api/sales",
            new SaleInput(project.Id, null, 2, new(new(2021, 5, 6), 60m, currency, 5m, null))
        );
        await PostAsync(
            "/api/spending/expenses",
            new ExpenseDetails(new(2021, 4, 5), "Solder", 100m, currency)
        );
        await PostAsync(
            "/api/parts",
            new
            {
                Name = name,
                QuantityInStock = 4,
                AverageCost = 1.5m,
                CostCurrency = currency,
                Vendors = Array.Empty<object>(),
            }
        );

        var balance = (await _client.GetFromJsonAsync<BalanceDto>("/api/balance", Cancel))!;

        decimal Of(IEnumerable<MoneyDto> money) => money.Single(m => m.Currency == currency).Amount;
        var year = balance.Years.Single(y => y.Year == 2021);
        Assert.Equal(15m, Of(year.Total.Money));
        Assert.Equal(-100m, Of(year.Months.Single(m => m.Month == 4).Total.Money));
        Assert.Equal(115m, Of(year.Months.Single(m => m.Month == 5).Total.Money));
        var result = year.Total.Projects.Single(p => p.Id == project.Id);
        Assert.Equal((name, 2), (result.Name, result.Sales.Boards));
        Assert.Equal(75m, Of(result.Sales.Profit));
        Assert.Equal(
            (6m, 20m),
            (Of(balance.Shelf.Parts.Totals), Of(balance.Shelf.Finished.Totals))
        );
    }

    private async Task<HttpResponseMessage> PostAsync(string url, object body)
    {
        var response = await _client.PostAsync(
            url,
            JsonContent.Create(body, body.GetType()),
            Cancel
        );
        response.EnsureSuccessStatusCode();
        return response;
    }
}
