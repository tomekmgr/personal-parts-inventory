using Ppi.Application.Dashboard;
using Ppi.Domain;

namespace Ppi.Application.Tests;

public sealed class DashboardTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Part _capacitor = CreatePart("Capacitor", 10);
    private readonly Part _resistor = CreatePart("Resistor", 100);

    [Fact]
    public void Adds_up_lines_with_the_same_part_and_says_what_runs_out_first()
    {
        var project = CreateProject(planned: 0, (_capacitor, 2), (_resistor, 5), (_capacitor, 1));

        var result = Assert.Single(Show(project).Projects);

        Assert.Equal(3, result.Buildable);
        Assert.Equal(["Capacitor"], result.LimitedBy);
        Assert.Empty(result.Missing);
    }

    [Fact]
    public void Lists_what_is_missing_for_the_plan()
    {
        var dashboard = Show(CreateProject(planned: 7, (_capacitor, 3), (_resistor, 5)));

        var missing = Assert.Single(dashboard.Projects.Single().Missing);
        Assert.Equal(new(_capacitor.Id, "Capacitor", 21, 10, 11, 1, null), missing);
        var order = Assert.Single(dashboard.ToOrder);
        Assert.Equal((_capacitor.Id, 21L, 11L), (order.Part.Id, order.Needed, order.Missing));
    }

    [Fact]
    public void Throws_away_what_is_left_of_a_strip()
    {
        var strip = Part.Create(
            new("Pin strip", 2, AverageCost: 2m, CostCurrency: "EUR"),
            Now
        ).Value;
        strip.Itemize(40, "pins", Now);
        var project = Project.Create("Altimeter", null, Now).Value;
        project.AddLine(new(1, UnitsEach: 6), strip);
        project.Plan(13, Now);

        var dashboard = DashboardDto.From([project], [strip], []);

        // Each strip gives 6 pieces of 6 pins, although 80 pins would be enough for 13.
        var shown = Assert.Single(dashboard.Projects);
        Assert.Equal(12, shown.Buildable);
        Assert.Equal(
            new(strip.Id, "Pin strip", 78, 80, 1, 40, "pins"),
            Assert.Single(shown.Missing)
        );
        Assert.Equal([new(0.333333m, "EUR")], shown.PartsCost.Totals);
        var order = Assert.Single(dashboard.ToOrder);
        Assert.Equal((78L, 1L), (order.Needed, order.Missing));
        Assert.Equal([new(2m, "EUR")], order.Cost.Totals);
    }

    [Fact]
    public void Estimates_what_boards_and_orders_cost()
    {
        // Paid 0.50 on average, but the vendor asks 0.60 now.
        var capacitor = Part.Create(
            new("Paid", 10, AverageCost: 0.5m, CostCurrency: "EUR"),
            Now
        ).Value;
        capacitor.AddVendor(Vendor.Create("TME").Value, "A", unitPrice: 0.6m, currency: "EUR");

        var dashboard = DashboardDto.From(
            [
                CreateProject(planned: 7, (capacitor, 2), (_resistor, 5), (capacitor, 1)),
                CreateProject(planned: 0, (capacitor, 1)),
            ],
            [capacitor, _resistor],
            []
        );

        var planned = dashboard.Projects.Single(p => p.PlannedQuantity == 7);
        Assert.Equal([new(1.5m, "EUR")], planned.BoardCost.Totals);
        Assert.Equal([new(10.5m, "EUR")], planned.PlanCost.Totals);
        Assert.False(planned.PlanCost.IsEstimated);
        Assert.Equal(1, planned.PlanCost.WithoutPrice);
        var idle = dashboard.Projects.Single(p => p.PlannedQuantity == 0);
        Assert.Equal([new(0.5m, "EUR")], idle.BoardCost.Totals);
        Assert.Empty(idle.PlanCost.Totals);
        // 21 needed, 10 in stock.
        Assert.Equal([new(6.6m, "EUR")], dashboard.ToOrder.Single().Cost.Totals);
        Assert.Equal([new(6.6m, "EUR")], dashboard.OrderCost.Totals);
        Assert.True(dashboard.OrderCost.IsEstimated);
    }

    [Fact]
    public void Adds_fixed_costs_and_compares_the_cost_with_the_sell_price()
    {
        var part = Part.Create(new("Paid", 10, AverageCost: 2m, CostCurrency: "PLN"), Now).Value;
        var project = CreateProject(planned: 3, (part, 4));
        project.SetPrices(30m, "PLN", [new("Cables", 5m, "PLN"), new("Tubing", 0.5m, "PLN")], Now);
        var mixed = CreateProject(planned: 0, (part, 1));
        mixed.SetPrices(30m, "PLN", [new("Case", 1m, "EUR")], Now);

        var dashboard = DashboardDto.From(
            [project, mixed],
            [part],
            [],
            new Dictionary<Guid, int> { [project.Id] = 2 }
        );

        var shown = dashboard.Projects.Single(p => p.Id == project.Id);
        Assert.Equal([2, 0], dashboard.Projects.Select(p => p.Finished));
        Assert.Equal([new(8m, "PLN")], shown.PartsCost.Totals);
        Assert.Equal([new(5.5m, "PLN")], shown.FixedCost.Totals);
        Assert.Equal([new(13.5m, "PLN")], shown.BoardCost.Totals);
        Assert.Equal([new(40.5m, "PLN")], shown.PlanCost.Totals);
        Assert.Equal(new(16.5m, "PLN"), shown.Profit);
        Assert.Equal(new(49.5m, "PLN"), shown.PlanProfit);
        // The app doesn't convert currencies, so it can't tell the profit here.
        var other = dashboard.Projects.Single(p => p.Id == mixed.Id);
        Assert.Equal(new(30m, "PLN"), other.SellPrice);
        Assert.Null(other.Profit);
        Assert.Null(other.PlanProfit);
    }

    [Fact]
    public void Without_a_plan_lists_what_is_missing_for_one_board_but_orders_nothing()
    {
        var dashboard = Show(CreateProject(planned: 0, (_capacitor, 12)));

        var result = dashboard.Projects.Single();
        Assert.Equal(0, result.Buildable);
        Assert.Equal(2, result.Missing.Single().Missing);
        Assert.Empty(dashboard.ToOrder);
    }

    [Fact]
    public void Plans_share_the_stock()
    {
        var first = CreateProject(planned: 2, (_capacitor, 3));
        var second = CreateProject(planned: 1, (_capacitor, 6), (_resistor, 1));

        var dashboard = Show(first, second);

        // Each is fine on its own: 6 of 10. Together they need 12.
        Assert.All(dashboard.Projects, p => Assert.Empty(p.Missing));
        Assert.All(dashboard.Projects, p => Assert.Equal(["Capacitor"], p.SharedShortage));
        var order = Assert.Single(dashboard.ToOrder);
        Assert.Equal((12L, 2L), (order.Needed, order.Missing));
        Assert.Equal([first.Name, second.Name], order.Projects);
    }

    [Fact]
    public void Lines_without_a_part_are_reported_and_not_counted()
    {
        var some = CreateProject(planned: 0, (_capacitor, 1), (null, 1));
        var none = CreateProject(planned: 3, (null, 1));

        var dashboard = Show(some, none);

        Assert.Equal([10L, null], dashboard.Projects.Select(p => p.Buildable));
        Assert.Equal([1, 1], dashboard.Projects.Select(p => p.LinesWithoutPart));
        Assert.Empty(dashboard.ToOrder);
    }

    [Fact]
    public void Handles_the_largest_quantities()
    {
        var max = ProjectLimits.Quantity;
        var project = CreateProject(ProjectLimits.PlannedQuantity, (_capacitor, max));

        Assert.Equal(1_000_000_000_000 - 10, Show(project).ToOrder.Single().Missing);
    }

    [Fact]
    public void Open_runs_come_before_plans()
    {
        var project = CreateProject(planned: 5, (_capacitor, 2));
        var run = AssemblyRun
            .Start(project, 3, [new("Top side", PhaseKind.Top)], [new(0, 2, _capacitor)], Now)
            .Value;
        run.Place(run.Steps.Single().Id, 1, Now);

        var dashboard = DashboardDto.From([project], [_capacitor], [run]);

        // 8 of 10 are left. The run still needs 4, so 4 are there for the 2 boards that stay planned.
        var result = dashboard.Projects.Single();
        Assert.Equal((2, 2L), (result.PlannedQuantity, result.Buildable));
        Assert.Empty(result.Missing);
        Assert.Empty(dashboard.ToOrder);

        project.Plan(4, Now);
        dashboard = DashboardDto.From([project], [_capacitor], [run]);
        Assert.Equal(
            new(_capacitor.Id, "Capacitor", 8, 4, 4, 1, null),
            dashboard.Projects[0].Missing[0]
        );
        var order = dashboard.ToOrder.Single();
        Assert.Equal((12L, 4L), (order.Needed, order.Missing));
        Assert.Equal([project.Name], order.Projects);
    }

    [Fact]
    public void Substitutes_count_as_the_same_part()
    {
        var substitute = CreatePart("Other capacitor", 41);
        _capacitor.AddSubstitute(substitute);
        var first = CreateProject(planned: 10, (_capacitor, 2));
        var second = CreateProject(planned: 10, (_capacitor, 1), (substitute, 2));
        var run = AssemblyRun
            .Start(first, 1, [new("Top side", PhaseKind.Top)], [new(0, 1, substitute)], Now)
            .Value;

        var dashboard = DashboardDto.From([first, second], [_capacitor, substitute], [run]);

        // 51 in stock, and the run needs 1 of them.
        Assert.Equal([25L, 16L], dashboard.Projects.Select(p => p.Buildable));
        Assert.All(dashboard.Projects, p => Assert.Empty(p.Missing));
        var substituted = Assert.Single(dashboard.Projects[0].Substituted);
        Assert.Equal(_capacitor.Id, substituted.Part.Id);
        Assert.Equal((substitute.Id, 41), Pick(Assert.Single(substituted.Substitutes)));
        Assert.Empty(dashboard.Projects[1].Substituted);
        Assert.Empty(dashboard.ToOrder);

        second.Plan(12, Now);
        dashboard = DashboardDto.From([first, second], [_capacitor, substitute], [run]);
        // 1 for the run, 9 x 2 and 12 x 3.
        var order = Assert.Single(dashboard.ToOrder);
        Assert.Equal((55L, 4L), (order.Needed, order.Missing));
        Assert.Equal(_capacitor.Id, order.Part.Id);
        // Named after the part that this project needs the most.
        Assert.Equal(["Other capacitor"], dashboard.Projects[1].SharedShortage);

        static (Guid, int) Pick(Parts.SubstituteDto part) => (part.Id, part.QuantityInStock);
    }

    [Fact]
    public void Suggests_similar_parts_in_stock_for_what_is_missing()
    {
        const string Name = "Capacitor: ceramic; 10uF; 16V; 0603";
        var needed = CreatePart(Name, 0);
        var similar = CreatePart(Name, 41);
        Part[] parts = [needed, similar, CreatePart(Name, 0), _capacitor];
        var project = CreateProject(planned: 0, (needed, 3));

        var suggestion = Assert.Single(DashboardDto.From([project], parts, []).Similar);
        Assert.Equal((needed.Id, similar.Id), (suggestion.Missing.Id, suggestion.Similar.Id));

        // Once the user agrees, nothing is missing.
        needed.AddSubstitute(similar);
        var dashboard = DashboardDto.From([project], parts, []);
        Assert.Empty(dashboard.Similar);
        Assert.Empty(dashboard.Projects.Single().Missing);
    }

    private DashboardDto Show(params Project[] projects) =>
        DashboardDto.From(projects, [_capacitor, _resistor], []);

    private static Part CreatePart(string name, int stock) =>
        Part.Create(new(name, stock), Now).Value;

    private static Project CreateProject(int planned, params (Part? Part, int Quantity)[] lines)
    {
        var project = Project.Create($"Project {Guid.NewGuid():N}", null, Now).Value;
        project.Plan(planned, Now);
        foreach (var (part, quantity) in lines)
        {
            project.AddLine(new(quantity, "X1"), part);
        }

        return project;
    }
}
