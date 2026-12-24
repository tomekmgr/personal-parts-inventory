namespace Ppi.Domain.Tests;

public sealed class ProjectTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private static Project CreateProject() => Project.Create("Weather station", null, Now).Value;

    [Fact]
    public void Create_trims_text_and_returns_every_broken_rule()
    {
        var project = Project.Create(" Weather station ", " ", Now).Value;
        var wrong = Project.Create(" ", new string('x', ProjectLimits.Notes + 1), Now);

        Assert.Equal("Weather station", project.Name);
        Assert.Null(project.Notes);
        Assert.Equal(
            ["Project.NameRequired", "Project.NotesTooLong"],
            wrong.Errors.Select(e => e.Code)
        );
    }

    [Fact]
    public void Update_changes_nothing_when_a_rule_is_broken()
    {
        var project = CreateProject();

        Assert.True(project.Update("", "New notes", Now.AddDays(1)).IsError);

        Assert.Equal("Weather station", project.Name);
        Assert.Null(project.Notes);
        Assert.Equal(Now, project.UpdatedAt);
    }

    [Fact]
    public void Plan_sets_how_many_to_build_and_survives_an_update()
    {
        var project = CreateProject();

        Assert.False(project.Plan(5, Now.AddDays(1)).IsError);
        project.Update("Renamed", null, Now.AddDays(2));

        Assert.Equal(5, project.PlannedQuantity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(ProjectLimits.PlannedQuantity + 1)]
    public void Plan_rejects_a_quantity_out_of_range(int? quantity)
    {
        var project = CreateProject();
        project.Plan(5, Now);

        var result = project.Plan(quantity, Now);

        Assert.Equal(ProjectErrors.PlannedQuantityOutOfRange, result.FirstError);
        Assert.Equal(5, project.PlannedQuantity);
    }

    [Fact]
    public void AddLine_keeps_the_order_and_allows_the_same_part_twice()
    {
        var project = CreateProject();
        var part = Part.Create(new("Capacitor", 5), Now).Value;

        project.AddLine(new(2, "C1,C2"), part);
        project.AddLine(new(1, "C3"), part);
        project.AddLine(new(1, "J1"));

        Assert.Equal(["C1,C2", "C3", "J1"], project.Lines.Select(l => l.References));
        Assert.Equal([0, 1, 2], project.Lines.Select(l => l.Position));
        Assert.Equal([part.Id, part.Id, null], project.Lines.Select(l => l.PartId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(ProjectLimits.Quantity + 1)]
    public void AddLine_rejects_a_quantity_out_of_range(int? quantity)
    {
        var project = CreateProject();

        var result = project.AddLine(new(quantity, "C1"));

        Assert.Equal(ProjectErrors.LineQuantityOutOfRange, result.FirstError);
        Assert.Empty(project.Lines);
    }

    [Fact]
    public void AddLine_rejects_a_line_that_says_nothing()
    {
        var result = CreateProject().AddLine(new(1, " ", Footprint: "0603"));

        Assert.Equal(ProjectErrors.LineEmpty, result.FirstError);
    }
}
