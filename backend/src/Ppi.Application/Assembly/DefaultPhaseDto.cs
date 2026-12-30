using System.Text.Json.Serialization;
using Ppi.Domain;

namespace Ppi.Application.Assembly;

/// <summary>A phase that new runs start with.</summary>
public sealed record DefaultPhaseDto(
    string Name,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PhaseKind>))] PhaseKind Kind
)
{
    public static DefaultPhaseDto From(DefaultPhase phase) => new(phase.Name, phase.Kind);
}
