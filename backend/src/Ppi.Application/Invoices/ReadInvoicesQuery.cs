using Ppi.Application.Abstractions;
using Ppi.Application.Parts;

namespace Ppi.Application.Invoices;

/// <summary>Finds the parts that a vendor's invoices list, and what is in stock of them already. Saves nothing.</summary>
/// <param name="Costs">What else is on the invoices, such as delivery. Only the numbers matter here.</param>
public sealed record ReadInvoicesQuery(
    string? Vendor,
    IReadOnlyList<InvoiceItem?>? Items,
    IReadOnlyList<InvoiceCost?>? Costs = null
) : IQuery<ReadInvoicesDto>;

/// <param name="Items">One for each requested item, in the same order.</param>
/// <param name="CostsAddedBefore">For each requested cost, in the same order, whether it was imported before.</param>
/// <param name="Problem">Why the vendor couldn't be asked, so that new parts have only what the file says.</param>
public sealed record ReadInvoicesDto(
    IReadOnlyList<ReadInvoiceItemDto> Items,
    IReadOnlyList<bool> CostsAddedBefore,
    string? Problem
);

/// <param name="Existing">The part in the inventory. Null if it isn't there yet.</param>
/// <param name="NewPart">What to add to the inventory if there is no such part. Otherwise null.</param>
/// <param name="AddedBefore">Whether this item was imported before.</param>
/// <param name="BoughtOn">The day on which the money for it was spent, if it was imported before with a price.</param>
/// <param name="Scanned">How many pieces of the same order were added by scanning their bags.</param>
public sealed record ReadInvoiceItemDto(
    PartDto? Existing,
    PartInput? NewPart,
    bool AddedBefore,
    DateOnly? BoughtOn,
    int Scanned
);
