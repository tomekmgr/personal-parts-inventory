using Ppi.Application.Abstractions;
using Ppi.Application.Assembly;

namespace Ppi.Application.Projects;

public sealed record ListProjectsQuery : IQuery<List<ProjectSummaryDto>>;

public sealed record GetProjectQuery(Guid Id) : IQuery<ProjectDto>;

/// <summary>Gets the picture of the board that was saved from a run together with its mount order.</summary>
public sealed record GetProjectDrawingQuery(Guid ProjectId) : IQuery<DrawingDto>;
