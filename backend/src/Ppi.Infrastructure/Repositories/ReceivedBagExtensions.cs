using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal static class ReceivedBagExtensions
{
    /// <summary>
    /// The bags of an order line that were scanned, and what an invoice listed of the same part.
    /// An invoice doesn't say which line of the order an item is.
    /// </summary>
    public static IQueryable<ReceivedBag> OfOrder(
        this IQueryable<ReceivedBag> bags,
        string orderLine,
        string order,
        string sku
    ) =>
        bags.Where(b =>
            b.Sku == sku
            && (b.OrderNumber == orderLine || (b.InvoiceLine != null && b.OrderNumber == order))
        );
}
