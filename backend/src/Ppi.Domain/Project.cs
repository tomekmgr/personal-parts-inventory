using ErrorOr;

namespace Ppi.Domain;

/// <summary>Something the user builds, with the parts that one board of it needs.</summary>
public sealed class Project
{
    private readonly List<ProjectLine> _lines = [];
    private readonly List<FixedCost> _fixedCosts = [];
    private readonly List<DefaultPhase> _phases = [];

    // For EF Core.
    private Project() { }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Notes { get; private set; }

    /// <summary>How many boards the user wants to build from now on. 0 while there is no plan.</summary>
    public int PlannedQuantity { get; private set; }

    /// <summary>What the user sells one board for. Null if they didn't say.</summary>
    public decimal? SellPrice { get; private set; }
    public string? SellCurrency { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<ProjectLine> Lines => _lines.AsReadOnly();

    /// <summary>What each board costs besides its parts.</summary>
    public IReadOnlyCollection<FixedCost> FixedCosts => _fixedCosts.AsReadOnly();

    /// <summary>
    /// What a new run starts with, in this order. Empty if the user didn't choose any for this project.
    /// </summary>
    public IReadOnlyCollection<DefaultPhase> Phases => _phases.AsReadOnly();

    /// <summary>The steps and their mount order that the user saved from a run, or null.</summary>
    public ProjectFlow? Flow { get; private set; }

    /// <summary>Creates a project, or returns every rule that the values break.</summary>
    public static ErrorOr<Project> Create(string? name, string? notes, DateTimeOffset now)
    {
        var project = new Project { Id = Guid.CreateVersion7(), CreatedAt = now };
        var updated = project.Update(name, notes, now);
        return updated.IsError ? updated.Errors : project;
    }

    /// <summary>Replaces the values, or changes nothing and returns every rule that they break.</summary>
    public ErrorOr<Updated> Update(string? name, string? notes, DateTimeOffset now)
    {
        var cleanName = Text.Clean(name);
        var cleanNotes = Text.Clean(notes);

        List<Error> errors = [];
        if (cleanName is null)
        {
            errors.Add(ProjectErrors.NameRequired);
        }

        Text.CheckLength(errors, cleanName, ProjectLimits.Name, "Project.Name", "name");
        Text.CheckLength(errors, cleanNotes, ProjectLimits.Notes, "Project.Notes", "notes");
        if (errors.Count > 0)
        {
            return errors;
        }

        Name = cleanName!;
        Notes = cleanNotes;
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>
    /// Replaces the sell price and the fixed costs, or changes nothing and returns every rule that they break.
    /// </summary>
    public ErrorOr<Updated> SetPrices(
        decimal? sellPrice,
        string? sellCurrency,
        IReadOnlyCollection<FixedCostDetails> fixedCosts,
        DateTimeOffset now
    )
    {
        if (fixedCosts.Count > ProjectLimits.FixedCosts)
        {
            return ProjectErrors.TooManyFixedCosts;
        }

        var price = Price.Create(sellPrice, sellCurrency);
        var costs = fixedCosts.Select((cost, index) => FixedCost.Create(Id, cost, index)).ToList();
        List<Error> errors =
        [
            .. price.ErrorsOrEmptyList.Select(e =>
                Error.Validation(e.Code, $"Sell price: {e.Description}")
            ),
            .. costs.SelectMany(c => c.ErrorsOrEmptyList),
        ];
        if (errors.Count > 0)
        {
            return errors;
        }

        SellPrice = price.Value?.Amount;
        SellCurrency = price.Value?.Currency;
        _fixedCosts.Clear();
        _fixedCosts.AddRange(costs.Select(c => c.Value));
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>
    /// Replaces the phases that new runs start with, or changes nothing and returns every rule that they break.
    /// None at all means that the project has no phases of its own. That also removes its flow.
    /// </summary>
    public ErrorOr<Updated> SetPhases(
        IReadOnlyCollection<AssemblyPhaseDetails> phases,
        DateTimeOffset now
    )
    {
        var created =
            phases.Count == 0 ? new List<DefaultPhase>() : DefaultPhase.CreateList(phases);
        if (created.IsError)
        {
            return created.Errors;
        }

        _phases.Clear();
        _phases.AddRange(created.Value);
        if (_phases.Count == 0)
        {
            Flow = null;
        }

        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>
    /// Makes new runs start with the phases, the steps and the mount order that a run of this project has now.
    /// </summary>
    public ErrorOr<Updated> SaveFlow(AssemblyRun run, DateTimeOffset now)
    {
        if (run.ProjectId != Id)
        {
            return AssemblyErrors.RunOfAnotherProject;
        }

        var phases = run.Phases.OrderBy(p => p.Position).ToList();
        var details = phases.ConvertAll(p => new AssemblyPhaseDetails(p.Name, p.Kind));
        var copied = DefaultPhase.CreateList(details);
        if (copied.IsError)
        {
            return copied.Errors;
        }

        var updated = SetPhases(details, now);
        if (updated.IsError)
        {
            return updated.Errors;
        }

        Flow ??= ProjectFlow.Create(Id);
        Flow.Replace(
            copied.Value,
            run.Steps.OrderBy(s => s.Position)
                .Select(s => FlowStep.Create(s, phases.FindIndex(p => p.Id == s.PhaseId))),
            now
        );
        return Result.Updated;
    }

    /// <summary>Sets how many boards the user wants to build. 0 removes the plan.</summary>
    public ErrorOr<Updated> Plan(int? quantity, DateTimeOffset now)
    {
        if (quantity is null or < 0 or > ProjectLimits.PlannedQuantity)
        {
            return ProjectErrors.PlannedQuantityOutOfRange;
        }

        PlannedQuantity = quantity.Value;
        UpdatedAt = now;
        return Result.Updated;
    }

    /// <summary>Lowers the plan by the boards that are now being built.</summary>
    internal void TakeFromPlan(int boards, DateTimeOffset now)
    {
        PlannedQuantity = Math.Max(0, PlannedQuantity - boards);
        UpdatedAt = now;
    }

    public void ClearLines() => _lines.Clear();

    /// <summary>
    /// Adds a line. Several lines can use the same part, and a line without a part is one
    /// that the user still has to find a part for.
    /// </summary>
    public ErrorOr<ProjectLine> AddLine(ProjectLineDetails details, Part? part = null)
    {
        if (_lines.Count >= ProjectLimits.Lines)
        {
            return ProjectErrors.TooManyLines;
        }

        var position = _lines.Count == 0 ? 0 : _lines.Max(l => l.Position) + 1;
        var created = ProjectLine.Create(Id, details, part, position);
        if (!created.IsError)
        {
            _lines.Add(created.Value);
        }

        return created;
    }
}
