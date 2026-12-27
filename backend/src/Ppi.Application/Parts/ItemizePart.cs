using ErrorOr;
using Ppi.Application.Abstractions;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Parts;

/// <param name="PackSize">How many units one bought piece gives, such as 40.</param>
/// <param name="Unit">What the units are called, such as "pins".</param>
/// <param name="Uses">
/// How many units each piece takes, for the lines of projects that use the part. Lines that are left out
/// take a whole one as it was bought, or keep what they have if the part is itemized already.
/// </param>
public sealed record ItemizeInput(
    int? PackSize,
    string? Unit,
    IReadOnlyList<ItemizedUseInput>? Uses = null
);

public sealed record ItemizedUseInput(Guid LineId, int? UnitsEach);

/// <summary>
/// Counts a part in units that are cut from what is bought, such as the pins of a strip. Converts the
/// stock, its cost, and what projects and assembly runs need.
/// </summary>
public sealed record ItemizePartCommand(Guid Id, ItemizeInput Input) : ICommand<PartDto>;

public sealed class ItemizePartCommandHandler(
    IPartRepository parts,
    IProjectRepository projects,
    IAssemblyRunRepository runs,
    IUnitOfWork unitOfWork,
    TimeProvider clock
) : ICommandHandler<ItemizePartCommand, PartDto>
{
    public async Task<ErrorOr<PartDto>> HandleAsync(
        ItemizePartCommand command,
        CancellationToken ct
    )
    {
        if (await parts.FindAsync(command.Id, ct) is not { } part)
        {
            return PartErrors.NotFound;
        }

        var (packSize, unit, uses) = command.Input;
        var wasItemized = part.IsItemized;
        var usedInRuns = await runs.FindUsingPartAsync(part.Id, ct);
        if (wasItemized && packSize != part.PackSize && usedInRuns.Count > 0)
        {
            return PartErrors.ItemizedInRun;
        }

        var itemized = part.Itemize(packSize, unit, clock.GetUtcNow());
        if (itemized.IsError)
        {
            return itemized.Errors;
        }

        var unitsEach = (uses ?? [])
            .DistinctBy(u => u.LineId)
            .ToDictionary(u => u.LineId, u => u.UnitsEach);
        List<Error> errors = [];
        Dictionary<Guid, int> byProject = [];
        foreach (var project in await projects.FindUsingPartAsync(part.Id, ct))
        {
            var lines = project.Lines.Where(l => l.PartId == part.Id).ToList();
            foreach (var line in lines)
            {
                var changed = line.ChangeUnitsEach(
                    unitsEach.GetValueOrDefault(line.Id),
                    wasItemized
                );
                errors.AddRange(
                    changed.ErrorsOrEmptyList.Select(e =>
                        Error.Validation(e.Code, $"{project.Name}: {e.Description}")
                    )
                );
            }

            byProject.Add(project.Id, lines.Max(l => l.UnitsEach));
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        if (!wasItemized)
        {
            foreach (var run in usedInRuns)
            {
                run.Itemize(part, byProject.TryGetValue(run.ProjectId, out var each) ? each : null);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);
        return PartDto.From(part);
    }
}
