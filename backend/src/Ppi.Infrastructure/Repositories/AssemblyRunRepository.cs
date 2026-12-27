using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class AssemblyRunRepository(PpiDbContext db) : IAssemblyRunRepository
{
    public Task<AssemblyRun?> FindAsync(Guid id, CancellationToken ct) =>
        db.AssemblyRuns.IncludeAll().FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<List<AssemblyRun>> FindUsingPartAsync(Guid partId, CancellationToken ct) =>
        db
            .AssemblyRuns.AsSplitQuery()
            .Include(r => r.Steps)
                .ThenInclude(s => s.Placements)
            .Where(r =>
                r.Steps.Any(s => s.PartId == partId || s.Placements.Any(p => p.PartId == partId))
            )
            .ToListAsync(ct);

    public void Add(AssemblyRun run) => db.AssemblyRuns.Add(run);

    public void Remove(AssemblyRun run) => db.AssemblyRuns.Remove(run);

    public Task<AssemblyDrawing?> FindDrawingAsync(Guid runId, CancellationToken ct) =>
        db.AssemblyDrawings.FirstOrDefaultAsync(d => d.RunId == runId, ct);

    public void AddDrawing(AssemblyDrawing drawing) => db.AssemblyDrawings.Add(drawing);
}
