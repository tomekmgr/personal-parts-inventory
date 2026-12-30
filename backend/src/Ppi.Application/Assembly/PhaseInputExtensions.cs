using Ppi.Domain;

namespace Ppi.Application.Assembly;

internal static class PhaseInputExtensions
{
    internal static List<AssemblyPhaseDetails> ToDetails(
        this IReadOnlyList<AssemblyPhaseInput?>? phases
    ) => [.. (phases ?? []).Select(p => new AssemblyPhaseDetails(p?.Name, p?.Kind))];
}
