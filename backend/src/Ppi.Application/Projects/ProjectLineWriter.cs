using ErrorOr;
using Ppi.Application.Parts;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Application.Projects;

/// <summary>Turns what the user entered into project lines, and adds the new parts that they need.</summary>
public sealed class ProjectLineWriter(
    IPartRepository parts,
    IVendorRepository vendors,
    TimeProvider clock
)
{
    /// <summary>
    /// Replaces the project's lines. Returns every rule that they break.
    /// If there are any, don't save the project.
    /// </summary>
    public async Task<List<Error>> ReplaceLinesAsync(
        Project project,
        IReadOnlyList<ProjectLineInput?>? entries,
        CancellationToken ct
    )
    {
        var lines = (entries ?? []).Select(l => l ?? new ProjectLineInput()).ToList();
        if (lines.Count > ProjectLimits.Lines)
        {
            return [ProjectErrors.TooManyLines];
        }

        var byId = (
            await parts.FindManyAsync([.. lines.Select(l => l.PartId).OfType<Guid>()], ct)
        ).ToDictionary(p => p.Id);
        var byNumber = (
            await parts.FindByManufacturerPartNumbersAsync(
                [
                    .. lines
                        .Select(l => Part.NormalizeNumber(l.NewPart?.ManufacturerPartNumber))
                        .OfType<string>(),
                ],
                ct
            )
        )
            .GroupBy(p => Part.NormalizeNumber(p.ManufacturerPartNumber)!)
            .ToDictionary(g => g.Key, g => g.First());

        List<Error> errors = [];
        project.ClearLines();
        foreach (var line in lines)
        {
            Part? part = null;
            if (line.PartId is { } id)
            {
                if (!byId.TryGetValue(id, out part))
                {
                    errors.Add(Label(PartErrors.NotFound, line));
                    continue;
                }
            }
            else if (line.NewPart is { } input)
            {
                var added = await FindOrAddPartAsync(input, byNumber, ct);
                if (added.IsError)
                {
                    errors.AddRange(added.Errors.Select(e => Label(e, line)));
                    continue;
                }

                part = added.Value;
            }

            var created = project.AddLine(line.ToDetails(), part);
            if (created.IsError)
            {
                errors.AddRange(created.Errors.Select(e => Label(e, line)));
            }
        }

        return errors;
    }

    private async Task<ErrorOr<Part>> FindOrAddPartAsync(
        PartInput input,
        Dictionary<string, Part> byNumber,
        CancellationToken ct
    )
    {
        var number = Part.NormalizeNumber(input.ManufacturerPartNumber);
        if (number is not null && byNumber.TryGetValue(number, out var known))
        {
            return known;
        }

        var details = input.ToDetails() with { QuantityInStock = input.QuantityInStock ?? 0 };
        var created = Part.Create(details, clock.GetUtcNow());
        if (created.IsError)
        {
            return created;
        }

        var errors = await created.Value.ReplaceVendorsAsync(input.Vendors, vendors, ct);
        if (errors.Count > 0)
        {
            return errors;
        }

        // Added right away, so that the next lines find this part and the vendors it created.
        parts.Add(created.Value);
        if (number is not null)
        {
            byNumber.Add(number, created.Value);
        }

        return created;
    }

    /// <summary>Says which line an error is about.</summary>
    private static Error Label(Error error, ProjectLineInput line) =>
        new[] { line.References, line.PartNumber, line.Value }.FirstOrDefault(t =>
            !string.IsNullOrWhiteSpace(t)
        )
            is { } label
            ? Error.Validation(error.Code, $"{Shorten(label.Trim())}: {error.Description}")
            : Error.Validation(error.Code, error.Description);

    private static string Shorten(string label) => label.Length <= 60 ? label : $"{label[..60]}…";
}
