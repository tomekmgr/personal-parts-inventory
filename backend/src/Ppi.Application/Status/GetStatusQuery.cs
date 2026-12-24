using Ppi.Application.Abstractions;

namespace Ppi.Application.Status;

/// <summary>Asks whether the app can reach its database.</summary>
public sealed record GetStatusQuery : IQuery<StatusDto>;

public sealed record StatusDto(bool DatabaseReachable);
