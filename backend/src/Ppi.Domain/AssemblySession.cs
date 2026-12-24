namespace Ppi.Domain;

/// <summary>
/// When a step is done. The bottom session comes after testing, and can also hold parts
/// that go in from the top but are soldered last.
/// </summary>
public enum AssemblySession
{
    Top,
    Bottom,
}
