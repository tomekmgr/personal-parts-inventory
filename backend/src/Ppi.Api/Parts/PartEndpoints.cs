using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ppi.Api.Data;

namespace Ppi.Api.Parts;

public static class PartEndpoints
{
    public static void MapPartEndpoints(this IEndpointRouteBuilder app)
    {
        var parts = app.MapGroup("/api/parts");
        parts.MapGet("/", ListAsync);
        parts.MapGet("/{id:guid}", GetAsync);
        parts.MapPost("/", CreateAsync);
        parts.MapPut("/{id:guid}", UpdateAsync);
        parts.MapDelete("/{id:guid}", DeleteAsync);

        app.MapGet("/api/vendors", ListVendorsAsync);
    }

    private static async Task<Ok<List<PartResponse>>> ListAsync(
        PpiDbContext db, CancellationToken cancellationToken, string? search = null)
    {
        var query = PartsWithVendors(db).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(p =>
                EF.Functions.ILike(p.Name, pattern, "\\")
                || EF.Functions.ILike(p.ManufacturerPartNumber!, pattern, "\\")
                || EF.Functions.ILike(p.Manufacturer!, pattern, "\\")
                || EF.Functions.ILike(p.Category!, pattern, "\\")
                || EF.Functions.ILike(p.Package!, pattern, "\\")
                || EF.Functions.ILike(p.Location!, pattern, "\\")
                || p.Vendors.Any(v =>
                    EF.Functions.ILike(v.Vendor.Name, pattern, "\\")
                    || EF.Functions.ILike(v.Sku!, pattern, "\\")));
        }

        var found = await query.OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(cancellationToken);
        return TypedResults.Ok(found.Select(PartResponse.From).ToList());
    }

    private static async Task<Results<Ok<PartResponse>, NotFound>> GetAsync(
        Guid id, PpiDbContext db, CancellationToken cancellationToken)
    {
        var part = await PartsWithVendors(db).AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        return part is null ? TypedResults.NotFound() : TypedResults.Ok(PartResponse.From(part));
    }

    private static async Task<Results<Created<PartResponse>, ProblemHttpResult>> CreateAsync(
        PartRequest request, PpiDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var part = new Part { Id = Guid.CreateVersion7(), Name = "", CreatedAt = now };
        db.Parts.Add(part);
        await ApplyAsync(part, request, now, db, cancellationToken);

        return await TrySaveAsync(db, cancellationToken)
            ? TypedResults.Created($"/api/parts/{part.Id}", PartResponse.From(part))
            : VendorConflict();
    }

    private static async Task<Results<Ok<PartResponse>, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id, PartRequest request, PpiDbContext db, TimeProvider clock, CancellationToken cancellationToken)
    {
        var part = await PartsWithVendors(db).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (part is null)
        {
            return TypedResults.NotFound();
        }

        await ApplyAsync(part, request, clock.GetUtcNow(), db, cancellationToken);

        return await TrySaveAsync(db, cancellationToken)
            ? TypedResults.Ok(PartResponse.From(part))
            : VendorConflict();
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, PpiDbContext db, CancellationToken cancellationToken)
    {
        var deleted = await db.Parts.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Ok<List<VendorResponse>>> ListVendorsAsync(
        PpiDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await db.Vendors
            .OrderBy(v => v.NormalizedName)
            .Select(v => new VendorResponse(v.Id, v.Name))
            .ToListAsync(cancellationToken));

    private static IQueryable<Part> PartsWithVendors(PpiDbContext db) =>
        db.Parts.Include(p => p.Vendors).ThenInclude(v => v.Vendor);

    /// <summary>Copies a validated request onto a part, creating vendors that don't exist yet.</summary>
    private static async Task ApplyAsync(
        Part part, PartRequest request, DateTimeOffset now, PpiDbContext db, CancellationToken cancellationToken)
    {
        part.Name = request.Name!.Trim();
        part.ManufacturerPartNumber = Clean(request.ManufacturerPartNumber);
        part.Manufacturer = Clean(request.Manufacturer);
        part.Category = Clean(request.Category);
        part.Package = Clean(request.Package);
        part.Location = Clean(request.Location);
        part.Notes = Clean(request.Notes);
        part.QuantityInStock = request.QuantityInStock!.Value;
        part.UpdatedAt = now;

        var names = request.Vendors.Select(v => Vendor.Normalize(v.VendorName!)).Distinct().ToList();
        var vendors = await db.Vendors
            .Where(v => names.Contains(v.NormalizedName))
            .ToDictionaryAsync(v => v.NormalizedName, cancellationToken);

        db.PartVendors.RemoveRange(part.Vendors);
        part.Vendors = [];

        foreach (var (position, entry) in request.Vendors.Index())
        {
            var normalizedName = Vendor.Normalize(entry.VendorName!);
            if (!vendors.TryGetValue(normalizedName, out var vendor))
            {
                vendor = new Vendor
                {
                    Id = Guid.CreateVersion7(),
                    Name = entry.VendorName!.Trim(),
                    NormalizedName = normalizedName,
                };
                db.Vendors.Add(vendor);
                vendors.Add(normalizedName, vendor);
            }

            var offer = new PartVendor
            {
                Id = Guid.CreateVersion7(),
                PartId = part.Id,
                VendorId = vendor.Id,
                Vendor = vendor,
                Sku = Clean(entry.Sku),
                Url = Clean(entry.Url),
                UnitPrice = entry.UnitPrice,
                Currency = Clean(entry.Currency)?.ToUpperInvariant(),
                Position = position,
            };
            db.PartVendors.Add(offer);
        }
    }

    /// <summary>Returns false when another request created one of the same new vendors first.</summary>
    private static async Task<bool> TrySaveAsync(PpiDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    private static ProblemHttpResult VendorConflict() => TypedResults.Problem(
        title: "A vendor with this name was just added. Save again.",
        statusCode: StatusCodes.Status409Conflict);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
