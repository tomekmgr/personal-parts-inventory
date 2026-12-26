using Microsoft.EntityFrameworkCore;
using Ppi.Domain;

namespace Ppi.Infrastructure.Repositories;

internal static class SaleExtensions
{
    /// <summary>
    /// Loads the boards that were sold and their costs. In one query, because a board has a cost per currency
    /// and that is nearly always one row. So nothing multiplies, and all rows are from the same moment.
    /// </summary>
    public static IQueryable<Sale> IncludeBoards(this IQueryable<Sale> sales) =>
        sales.AsSingleQuery().Include(s => s.Boards);
}
