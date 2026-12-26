using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Invoices;

/// <summary>Finds the parts that a vendor's invoices list, and what is in stock of them already. Saves nothing.</summary>
public sealed record ReadInvoicesQuery(string? Vendor, IReadOnlyList<InvoiceItem?>? Items)
    : IQuery<ReadInvoicesDto>;

/// <param name="Items">One for each requested item, in the same order.</param>
/// <param name="Problem">Why the vendor couldn't be asked, so that new parts have only what the file says.</param>
public sealed record ReadInvoicesDto(IReadOnlyList<ReadInvoiceItemDto> Items, string? Problem);

/// <param name="Existing">The part in the inventory. Null if it isn't there yet.</param>
/// <param name="NewPart">What to add to the inventory if there is no such part. Otherwise null.</param>
/// <param name="AddedBefore">Whether this item was imported before.</param>
/// <param name="Scanned">How many pieces of the same order were added by scanning their bags.</param>
public sealed record ReadInvoiceItemDto(
    PartDto? Existing,
    PartInput? NewPart,
    bool AddedBefore,
    int Scanned
);
