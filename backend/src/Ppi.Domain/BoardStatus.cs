namespace Ppi.Domain;

public enum BoardStatus
{
    Untested,
    Works,

    /// <summary>The board failed its test. It gets no more parts.</summary>
    SetAside,
}
