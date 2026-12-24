using ErrorOr;
using Ppi.Application.Parts;

namespace Ppi.Application.Import;

/// <summary>A vendor's catalog that parts can be fetched from.</summary>
public interface IPartSource
{
    /// <summary>
    /// Finds parts by manufacturer part number or by the vendor's own symbol.
    /// Numbers that the vendor doesn't know are left out of the result.
    /// </summary>
    Task<ErrorOr<IReadOnlyList<SourcePart>>> FindAsync(
        IReadOnlyList<string> numbers,
        CancellationToken ct
    );
}

/// <summary>A part that a vendor sells. The stock quantity is left empty, because only the user knows it.</summary>
/// <param name="Number">The requested number that this part answers, as it was requested.</param>
public sealed record SourcePart(string Number, PartInput Part);
