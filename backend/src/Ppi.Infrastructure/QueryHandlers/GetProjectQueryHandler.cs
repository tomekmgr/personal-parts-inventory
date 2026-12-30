using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Ppi.Application.Abstractions;
using Ppi.Application.Projects;
using Ppi.Domain;

namespace Ppi.Infrastructure.QueryHandlers;

public sealed class GetProjectQueryHandler(PpiDbContext db)
    : IQueryHandler<GetProjectQuery, ProjectDto>
{
    public async Task<ErrorOr<ProjectDto>> HandleAsync(GetProjectQuery query, CancellationToken ct)
    {
        var project = await db
            .Projects.AsNoTrackingWithIdentityResolution()
            .AsSplitQuery()
            .Include(p => p.FixedCosts)
            .Include(p => p.Flow)
            .Include(p => p.Lines)
                .ThenInclude(l => l.Part!)
                    .ThenInclude(p => p.SubstituteGroup!)
                        .ThenInclude(g => g.Parts)
            .FirstOrDefaultAsync(p => p.Id == query.Id, ct);
        return project is null ? ProjectErrors.NotFound : ProjectDto.From(project);
    }
}
