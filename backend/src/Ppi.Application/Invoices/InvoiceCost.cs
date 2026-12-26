using Ppi.Domain;

namespace Ppi.Application.Invoices;

/// <summary>Something on a vendor's invoice that isn't a part, such as delivery.</summary>
/// <param name="ItemNumber">Where it is on the invoice, such as "3".</param>
/// <param name="IssuedOn">The date of the invoice. Null for today.</param>
public sealed record InvoiceCost(
    string? InvoiceNumber,
    string? ItemNumber,
    string? Name = null,
    decimal? Amount = null,
    string? Currency = null,
    DateOnly? IssuedOn = null
)
{
    internal string? Line => ReceivedBag.InvoiceLineOf(InvoiceNumber, ItemNumber);
}
