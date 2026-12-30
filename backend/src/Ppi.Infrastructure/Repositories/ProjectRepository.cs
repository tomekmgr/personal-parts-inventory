using Microsoft.EntityFrameworkCore;
using Ppi.Domain;
using Ppi.Domain.Repositories;

namespace Ppi.Infrastructure.Repositories;

internal sealed class ProjectRepository(PpiDbContext db) : IProjectRepository
{
    public Task<Project?> FindAsync(Guid id, CancellationToken ct) =>
        db
            .Projects.AsSplitQuery()
            .Include(p => p.FixedCosts)
            .Include(p => p.Flow)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Part!)
                    .ThenInclude(p => p.SubstituteGroup!)
                        .ThenInclude(g => g.Parts)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<List<string>> FindNamesUsingPartAsync(Guid partId, CancellationToken ct) =>
        db
            .Projects.Where(p => p.Lines.Any(l => l.PartId == partId))
            .OrderBy(p => p.Name)
            .Select(p => p.Name)
            .ToListAsync(ct);

    public Task<List<Project>> FindUsingPartAsync(Guid partId, CancellationToken ct) =>
        db
            .Projects.Include(p => p.Lines)
                .ThenInclude(l => l.Part)
            .Where(p => p.Lines.Any(l => l.PartId == partId))
            .OrderBy(p => p.Name)
            .ToListAsync(ct);

    public void Add(Project project) => db.Projects.Add(project);

    public void Remove(Project project) => db.Projects.Remove(project);

    public Task<ProjectDrawing?> FindDrawingAsync(Guid projectId, CancellationToken ct) =>
        db.ProjectDrawings.FirstOrDefaultAsync(d => d.ProjectId == projectId, ct);

    public void AddDrawing(ProjectDrawing drawing) => db.ProjectDrawings.Add(drawing);
}
