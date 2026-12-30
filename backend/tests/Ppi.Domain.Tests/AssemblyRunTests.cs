namespace Ppi.Domain.Tests;

public sealed class AssemblyRunTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly Project _project = Project.Create("Weather station", null, Now).Value;
    private readonly Part _capacitor = Part.Create(new("Capacitor", 5), Now).Value;

    private static readonly AssemblyPhaseDetails[] Phases =
    [
        new("Top side", PhaseKind.Top),
        new("Test 1", PhaseKind.Test),
        new("Bottom side", PhaseKind.Bottom),
        new("Test 2", PhaseKind.Test),
        new("Package", PhaseKind.Other),
    ];

    private AssemblyRun Start(int boards = 3) =>
        AssemblyRun
            .Start(
                _project,
                boards,
                Phases,
                [
                    new(0, 2, _capacitor, "C1, C2"),
                    new(2, 1, _capacitor, "C3"),
                    new(2, 1, References: "J1"),
                ],
                Now
            )
            .Value;

    private static Guid PhaseOf(AssemblyRun run, string name) =>
        run.Phases.Single(p => p.Name == name).Id;

    private static Guid StepOf(AssemblyRun run, string references) =>
        run.Steps.Single(s => s.References == references).Id;

    [Fact]
    public void Start_takes_the_boards_off_the_plan_but_no_stock()
    {
        _project.Plan(5, Now);

        var run = Start(boards: 3);

        Assert.Equal(2, _project.PlannedQuantity);
        Assert.Equal(5, _capacitor.QuantityInStock);
        Assert.Equal([1, 2, 3], run.Boards.Select(b => b.Number));
        Assert.Equal(["Capacitor", "Capacitor", "J1"], run.Steps.Select(s => s.Name));
        Assert.Equal(9, run.RemainingParts()[_capacitor.Id].Sum(c => c.Count));
    }

    [Fact]
    public void A_project_keeps_the_flow_that_a_run_had_when_it_was_saved()
    {
        var run = Start();
        Assert.False(_project.SaveFlow(run, Now).IsError);
        var flow = _project.Flow!;

        // Trying another order in the run doesn't change what was saved.
        run.Arrange([
            (StepOf(run, "J1"), PhaseOf(run, "Package")),
            (StepOf(run, "C3"), PhaseOf(run, "Bottom side")),
            (StepOf(run, "C1, C2"), PhaseOf(run, "Top side")),
        ]);
        Assert.Equal(Phases.Select(p => p.Name), _project.Phases.Select(p => p.Name));
        Assert.Equal(Phases.Select(p => p.Kind!.Value), flow.Phases.Select(p => p.Kind));
        Assert.Equal(
            [(0, "C1, C2", _capacitor.Id), (2, "C3", _capacitor.Id), (2, "J1", (Guid?)null)],
            flow.Steps.Select(s => (s.Phase, s.References, s.PartId))
        );

        Assert.False(_project.SaveFlow(run, Now.AddDays(1)).IsError);
        Assert.Equal(["J1", "C3", "C1, C2"], flow.Steps.Select(s => s.References));
        Assert.Equal([4, 2, 0], flow.Steps.Select(s => s.Phase));
        Assert.Equal(Now.AddDays(1), flow.SavedAt);

        // Other phases keep the order. Without any, there is no flow.
        _project.SetPhases([new("Front", PhaseKind.Top)], Now);
        Assert.Same(flow, _project.Flow);
        _project.SetPhases([], Now);
        Assert.Null(_project.Flow);
    }

    [Fact]
    public void ChangePhases_keeps_what_was_placed_and_moves_the_steps_of_a_removed_phase()
    {
        var run = Start();
        var (top, bottom) = (PhaseOf(run, "Top side"), PhaseOf(run, "Bottom side"));
        var test = PhaseOf(run, "Test 1");
        run.Place(StepOf(run, "C1, C2"), 1, Now);
        run.Check(test, 2, false, Now);

        var changed = run.ChangePhases([
            new(null, " Clean ", PhaseKind.Other, []),
            new(bottom, "Back", null, [top]),
            new(PhaseOf(run, "Test 2"), "Test 1", null, []),
        ]);

        Assert.False(changed.IsError);
        var phases = run.Phases.OrderBy(p => p.Position).ToList();
        Assert.Equal(["Clean", "Back", "Test 1"], phases.Select(p => p.Name));
        Assert.Equal(
            [PhaseKind.Other, PhaseKind.Bottom, PhaseKind.Test],
            phases.Select(p => p.Kind)
        );
        Assert.Equal(bottom, phases[1].Id);
        // The steps that moved are the last ones.
        Assert.Equal(
            ["C3", "J1", "C1, C2"],
            run.Steps.OrderBy(s => s.Position).Select(s => s.References)
        );
        Assert.All(run.Steps, s => Assert.Equal(bottom, s.PhaseId));
        Assert.True(run.Steps.Single(s => s.References == "C1, C2").IsPlacedOn(1));
        // The failed test is gone.
        Assert.False(run.IsSetAside(2));
    }

    [Fact]
    public void ChangePhases_changes_nothing_when_a_rule_is_broken()
    {
        var run = Start();
        var (top, bottom) = (PhaseOf(run, "Top side"), PhaseOf(run, "Bottom side"));
        var test = PhaseOf(run, "Test 1");
        PhaseChange keepTop = new(top, "Front", null, []);

        Assert.Equal(AssemblyErrors.StepsWithoutPhase, run.ChangePhases([keepTop]).FirstError);
        Assert.Equal(
            AssemblyErrors.PhaseTakesNoSteps,
            run.ChangePhases([keepTop, new(test, "Test", null, [bottom])]).FirstError
        );
        Assert.Equal(
            AssemblyErrors.PhasesDontMatch,
            run.ChangePhases([keepTop, new(Guid.NewGuid(), "Gone", null, [bottom])]).FirstError
        );
        Assert.Equal(
            AssemblyErrors.PhasesDontMatch,
            run.ChangePhases([keepTop, new(bottom, "Back", null, [top])]).FirstError
        );
        Assert.Equal(
            AssemblyErrors.PhaseNameRepeated,
            run.ChangePhases([keepTop, new(bottom, "FRONT", null, [])]).FirstError
        );
        Assert.Equal(AssemblyErrors.PhasesOutOfRange, run.ChangePhases([]).FirstError);

        Assert.Equal(Phases.Select(p => p.Name), run.Phases.Select(p => p.Name));
    }

    [Fact]
    public void A_project_refuses_the_flow_of_another_project()
    {
        var other = Project.Create("Other", null, Now).Value;

        Assert.Equal(AssemblyErrors.RunOfAnotherProject, other.SaveFlow(Start(), Now).FirstError);

        Assert.Null(other.Flow);
        Assert.Empty(other.Phases);
    }

    [Fact]
    public void Start_returns_every_broken_rule_and_keeps_the_plan()
    {
        _project.Plan(5, Now);

        var empty = AssemblyRun.Start(_project, 0, [], [], Now);
        var wrong = AssemblyRun.Start(
            _project,
            1,
            Phases,
            [new(null, 0), new(1, 1, _capacitor)],
            Now
        );

        Assert.Equal(
            [
                AssemblyErrors.BoardsOutOfRange,
                AssemblyErrors.PhasesOutOfRange,
                AssemblyErrors.StepsOutOfRange,
            ],
            empty.Errors
        );
        Assert.Equal(
            [
                ProjectErrors.LineEmpty,
                AssemblyErrors.PhaseUnknown,
                ProjectErrors.LineQuantityOutOfRange,
                AssemblyErrors.PhaseTakesNoSteps,
            ],
            wrong.Errors
        );
        Assert.Equal(5, _project.PlannedQuantity);
    }

    [Fact]
    public void Place_takes_parts_once_and_Unplace_puts_them_back()
    {
        var run = Start();
        var step = StepOf(run, "C1, C2");

        run.Place(step, 1, Now);
        run.Place(step, 1, Now);
        Assert.Equal(3, _capacitor.QuantityInStock);
        Assert.Equal(7, run.RemainingParts()[_capacitor.Id].Sum(c => c.Count));

        run.Unplace(step, 1, Now);
        run.Unplace(step, 1, Now);
        Assert.Equal(5, _capacitor.QuantityInStock);
        Assert.False(_capacitor.NeedsCount);
    }

    [Fact]
    public void Placing_more_than_the_stock_says_asks_for_a_count()
    {
        var run = Start();
        var step = StepOf(run, "C1, C2");
        for (var board = 1; board <= 3; board++)
        {
            Assert.False(run.Place(step, board, Now).IsError);
        }

        Assert.Equal(0, _capacitor.QuantityInStock);
        Assert.True(_capacitor.NeedsCount);

        // Only the one piece that came out of stock goes back.
        run.Unplace(step, 3, Now);
        Assert.Equal(1, _capacitor.QuantityInStock);

        _capacitor.Update(new("Capacitor", 7), Now);
        Assert.False(_capacitor.NeedsCount);
    }

    [Fact]
    public void A_board_set_aside_gets_no_more_parts()
    {
        var run = Start();
        run.Place(StepOf(run, "C1, C2"), 2, Now);

        run.Check(PhaseOf(run, "Test 1"), 2, false, Now);

        Assert.Equal(AssemblyErrors.BoardSetAside, run.Place(StepOf(run, "C3"), 2, Now).FirstError);
        Assert.Equal(6, run.RemainingParts()[_capacitor.Id].Sum(c => c.Count));
        run.Check(PhaseOf(run, "Test 1"), 2, true, Now);
        Assert.False(run.Place(StepOf(run, "C3"), 2, Now).IsError);
    }

    [Fact]
    public void Arrange_needs_every_step_once()
    {
        var run = Start();
        var (first, second, third) = (StepOf(run, "C1, C2"), StepOf(run, "C3"), StepOf(run, "J1"));

        var (top, bottom) = (PhaseOf(run, "Top side"), PhaseOf(run, "Bottom side"));

        var wrong = run.Arrange([(first, top), (first, top), (third, top)]);
        var right = run.Arrange([(third, top), (first, bottom), (second, bottom)]);

        Assert.Equal(AssemblyErrors.StepsDontMatch, wrong.FirstError);
        Assert.Equal(
            AssemblyErrors.PhaseTakesNoSteps,
            run.Arrange([(first, PhaseOf(run, "Test 1"))]).FirstError
        );
        Assert.Equal(
            AssemblyErrors.PhaseUnknown,
            run.Arrange([(first, Guid.NewGuid())]).FirstError
        );
        Assert.False(right.IsError);
        Assert.Equal(
            ["J1", "C1, C2", "C3"],
            run.Steps.OrderBy(s => s.Position).Select(s => s.References)
        );
        Assert.Equal(top, run.Steps.Single(s => s.Id == third).PhaseId);
    }

    [Fact]
    public void Unknown_steps_and_boards_are_refused()
    {
        var run = Start();

        Assert.Equal(AssemblyErrors.StepNotFound, run.Place(Guid.NewGuid(), 1, Now).FirstError);
        Assert.Equal(AssemblyErrors.BoardNotFound, run.Place(StepOf(run, "C3"), 4, Now).FirstError);
        Assert.Equal(
            AssemblyErrors.BoardNotFound,
            run.Check(PhaseOf(run, "Test 1"), 0, true, Now).FirstError
        );
    }

    [Fact]
    public void A_board_is_finished_when_every_phase_is_done()
    {
        var run = Start();
        run.Check(PhaseOf(run, "Package"), 1, true, Now);
        run.Check(PhaseOf(run, "Test 1"), 1, true, Now);
        run.Check(PhaseOf(run, "Test 2"), 1, true, Now);
        run.Place(StepOf(run, "C1, C2"), 1, Now);
        run.Place(StepOf(run, "C3"), 1, Now);
        Assert.False(run.IsFinished(1));

        run.Place(StepOf(run, "J1"), 1, Now);
        Assert.True(run.IsFinished(1));
        Assert.False(run.IsFinished(2));

        run.Check(PhaseOf(run, "Package"), 1, null, Now);
        Assert.False(run.IsFinished(1));
    }

    [Fact]
    public void A_side_without_parts_has_nothing_to_do()
    {
        var run = AssemblyRun
            .Start(
                _project,
                1,
                [new("Top side", PhaseKind.Top), new("Bottom side", PhaseKind.Bottom)],
                [new(0, 1, _capacitor)],
                Now
            )
            .Value;

        run.Place(run.Steps.Single().Id, 1, Now);

        Assert.True(run.IsFinished(1));
    }

    [Fact]
    public void Each_test_keeps_its_own_result()
    {
        var run = Start();
        run.Check(PhaseOf(run, "Test 1"), 1, true, Now);
        run.Check(PhaseOf(run, "Test 2"), 1, false, Now);

        Assert.True(run.IsSetAside(1));
        // Another test can't bring the board back.
        Assert.Equal(
            AssemblyErrors.BoardSetAside,
            run.Check(PhaseOf(run, "Test 1"), 1, true, Now).FirstError
        );
        run.Check(PhaseOf(run, "Test 2"), 1, true, Now);
        Assert.False(run.IsSetAside(1));
    }

    [Fact]
    public void Only_tests_fail_and_mounting_is_not_marked()
    {
        var run = Start();

        Assert.Equal(
            AssemblyErrors.OnlyTestsFail,
            run.Check(PhaseOf(run, "Package"), 1, false, Now).FirstError
        );
        Assert.Equal(
            AssemblyErrors.PhaseHasNoCheck,
            run.Check(PhaseOf(run, "Top side"), 1, true, Now).FirstError
        );
        Assert.Equal(
            AssemblyErrors.PhaseNotFound,
            run.Check(Guid.NewGuid(), 1, true, Now).FirstError
        );
    }

    [Fact]
    public void Phases_need_a_kind_and_their_own_names()
    {
        AssemblyStepDetails[] steps = [new(0, 1, _capacitor)];

        var empty = AssemblyRun.Start(_project, 1, [new(" ", null)], steps, Now);
        var same = AssemblyRun.Start(
            _project,
            1,
            [new("Side", PhaseKind.Top), new("side", PhaseKind.Bottom)],
            steps,
            Now
        );

        Assert.Equal(
            [AssemblyErrors.PhaseNameRequired, AssemblyErrors.PhaseKindUnknown],
            empty.Errors
        );
        Assert.Equal([AssemblyErrors.PhaseNameRepeated], same.Errors);
    }

    [Fact]
    public void AdjustStock_does_not_go_below_zero()
    {
        Assert.False(_capacitor.AdjustStock(-5, Now).IsError);
        Assert.Equal(PartErrors.QuantityNegative, _capacitor.AdjustStock(-1, Now).FirstError);
        Assert.Equal(0, _capacitor.QuantityInStock);
    }

    [Fact]
    public void A_substitute_is_used_for_the_boards_that_are_still_open()
    {
        var substitute = Part.Create(new("Other capacitor", 10), Now).Value;
        var run = Start();
        var step = StepOf(run, "C1, C2");
        Assert.Equal(AssemblyErrors.NotASubstitute, run.UsePart(step, substitute).FirstError);
        _capacitor.AddSubstitute(substitute);
        run.Place(step, 1, Now);

        Assert.False(run.UsePart(step, substitute).IsError);
        run.Place(step, 2, Now);
        Assert.Equal((3, 8), (_capacitor.QuantityInStock, substitute.QuantityInStock));

        // Each board gives back what it got.
        run.Unplace(step, 1, Now);
        run.Unplace(step, 2, Now);
        Assert.Equal((5, 10), (_capacitor.QuantityInStock, substitute.QuantityInStock));

        Assert.Equal(
            AssemblyErrors.NotASubstitute,
            run.UsePart(StepOf(run, "J1"), substitute).FirstError
        );
        Assert.Equal(
            AssemblyErrors.StepNotFound,
            run.UsePart(Guid.NewGuid(), substitute).FirstError
        );
    }
}
