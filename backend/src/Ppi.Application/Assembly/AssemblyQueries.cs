using Ppi.Application.Abstractions;

namespace Ppi.Application.Assembly;

/// <summary>Lists all runs, newest first.</summary>
public sealed record ListAssemblyRunsQuery : IQuery<List<AssemblyRunSummaryDto>>;

public sealed record GetAssemblyRunQuery(Guid Id) : IQuery<AssemblyRunDto>;

public sealed record GetDrawingQuery(Guid RunId) : IQuery<DrawingDto>;
