namespace Ppi.Domain;

/// <summary>Parts that the user says can replace each other, such as the same capacitor from two makers.</summary>
public sealed class SubstituteGroup
{
    private readonly List<Part> _parts = [];

    // For EF Core.
    private SubstituteGroup() { }

    public Guid Id { get; private set; }
    public IReadOnlyCollection<Part> Parts => _parts.AsReadOnly();

    internal static SubstituteGroup Create() => new() { Id = Guid.CreateVersion7() };

    internal void Add(Part part) => _parts.Add(part);

    internal void Remove(Part part) => _parts.Remove(part);
}
