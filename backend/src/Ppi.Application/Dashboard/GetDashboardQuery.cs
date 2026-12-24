using Ppi.Application.Abstractions;

namespace Ppi.Application.Dashboard;

public sealed record GetDashboardQuery : IQuery<DashboardDto>;
