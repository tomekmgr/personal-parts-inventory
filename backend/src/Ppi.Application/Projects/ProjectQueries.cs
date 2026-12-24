using Ppi.Application.Abstractions;

namespace Ppi.Application.Projects;

public sealed record ListProjectsQuery : IQuery<List<ProjectSummaryDto>>;

public sealed record GetProjectQuery(Guid Id) : IQuery<ProjectDto>;
