using System.ComponentModel.DataAnnotations;
using Ppi.Api.Data;

namespace Ppi.Api.Parts;

/// <summary>Body for creating a part and for replacing one.</summary>
public class PartRequest : IValidatableObject
{
    [Required(ErrorMessage = "Enter a name.")]
    [StringLength(PartLimits.Name, ErrorMessage = "The name can have at most {1} characters.")]
    public string? Name { get; set; }

    [StringLength(PartLimits.ShortText, ErrorMessage = "The manufacturer part number can have at most {1} characters.")]
    public string? ManufacturerPartNumber { get; set; }

    [StringLength(PartLimits.ShortText, ErrorMessage = "The manufacturer can have at most {1} characters.")]
    public string? Manufacturer { get; set; }

    [StringLength(PartLimits.ShortText, ErrorMessage = "The category can have at most {1} characters.")]
    public string? Category { get; set; }

    [StringLength(PartLimits.ShortText, ErrorMessage = "The package can have at most {1} characters.")]
    public string? Package { get; set; }

    [StringLength(PartLimits.ShortText, ErrorMessage = "The location can have at most {1} characters.")]
    public string? Location { get; set; }

    [StringLength(PartLimits.Notes, ErrorMessage = "The notes can have at most {1} characters.")]
    public string? Notes { get; set; }

    [Required(ErrorMessage = "Enter the quantity in stock.")]
    [Range(0, int.MaxValue, ErrorMessage = "The quantity in stock can't be negative.")]
    public int? QuantityInStock { get; set; }

    public List<PartVendorRequest> Vendors { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Vendors is null || Vendors.Any(v => v is null))
        {
            yield return new ValidationResult("The vendors must be a list of vendors.", [nameof(Vendors)]);
            yield break;
        }

        var repeated = Vendors
            .Where(v => !string.IsNullOrWhiteSpace(v.VendorName))
            .GroupBy(v => (Vendor.Normalize(v.VendorName!), (v.Sku ?? "").Trim()))
            .FirstOrDefault(g => g.Count() > 1);
        if (repeated is not null)
        {
            yield return new ValidationResult(
                $"{repeated.First().VendorName!.Trim()} is listed twice. Give each entry a different SKU, or remove one.",
                [nameof(Vendors)]);
        }
    }
}

public class PartVendorRequest : IValidatableObject
{
    [Required(ErrorMessage = "Enter the vendor's name.")]
    [StringLength(PartLimits.ShortText, ErrorMessage = "The vendor's name can have at most {1} characters.")]
    public string? VendorName { get; set; }

    [StringLength(PartLimits.ShortText, ErrorMessage = "The SKU can have at most {1} characters.")]
    public string? Sku { get; set; }

    [StringLength(PartLimits.Url, ErrorMessage = "The link can have at most {1} characters.")]
    public string? Url { get; set; }

    [Range(typeof(decimal), "0", "999999999", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The unit price must be between 0 and 999,999,999.")]
    public decimal? UnitPrice { get; set; }

    [RegularExpression("^[A-Za-z]{3}$", ErrorMessage = "The currency must be a three-letter code, such as EUR.")]
    public string? Currency { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // The link is shown as a clickable address, so only web addresses are safe to store.
        if (!string.IsNullOrWhiteSpace(Url)
            && !(Uri.TryCreate(Url.Trim(), UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
        {
            yield return new ValidationResult("The link must start with http:// or https://.", [nameof(Url)]);
        }

        if (UnitPrice is not null && string.IsNullOrWhiteSpace(Currency))
        {
            yield return new ValidationResult("Enter a currency for the price.", [nameof(Currency)]);
        }
    }
}

public record PartResponse(
    Guid Id,
    string Name,
    string? ManufacturerPartNumber,
    string? Manufacturer,
    string? Category,
    string? Package,
    string? Location,
    string? Notes,
    int QuantityInStock,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<PartVendorResponse> Vendors)
{
    public static PartResponse From(Part part) => new(
        part.Id,
        part.Name,
        part.ManufacturerPartNumber,
        part.Manufacturer,
        part.Category,
        part.Package,
        part.Location,
        part.Notes,
        part.QuantityInStock,
        part.CreatedAt,
        part.UpdatedAt,
        [.. part.Vendors.OrderBy(v => v.Position).Select(v =>
            new PartVendorResponse(v.VendorId, v.Vendor.Name, v.Sku, v.Url, v.UnitPrice, v.Currency))]);
}

public record PartVendorResponse(
    Guid VendorId,
    string VendorName,
    string? Sku,
    string? Url,
    decimal? UnitPrice,
    string? Currency);

public record VendorResponse(Guid Id, string Name);
