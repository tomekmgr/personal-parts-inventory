using FluentValidation;
using Ppi.Domain;

namespace Ppi.Application.Parts;

public class PartInputValidator : AbstractValidator<PartInput>
{
    public PartInputValidator()
    {
        RuleFor(p => p.Name)
            .NotEmpty().WithMessage("Enter a name.")
            .MaximumLength(PartLimits.Name).WithMessage("The name can have at most {MaxLength} characters.");
        RuleFor(p => p.ManufacturerPartNumber)
            .MaximumLength(PartLimits.ShortText).WithMessage("The manufacturer part number can have at most {MaxLength} characters.");
        RuleFor(p => p.Manufacturer)
            .MaximumLength(PartLimits.ShortText).WithMessage("The manufacturer can have at most {MaxLength} characters.");
        RuleFor(p => p.Category)
            .MaximumLength(PartLimits.ShortText).WithMessage("The category can have at most {MaxLength} characters.");
        RuleFor(p => p.Package)
            .MaximumLength(PartLimits.ShortText).WithMessage("The package can have at most {MaxLength} characters.");
        RuleFor(p => p.Location)
            .MaximumLength(PartLimits.ShortText).WithMessage("The location can have at most {MaxLength} characters.");
        RuleFor(p => p.Notes)
            .MaximumLength(PartLimits.Notes).WithMessage("The notes can have at most {MaxLength} characters.");
        RuleFor(p => p.QuantityInStock)
            .NotNull().WithMessage("Enter the quantity in stock.")
            .GreaterThanOrEqualTo(0).WithMessage("The quantity in stock can't be negative.");

        RuleFor(p => p.Vendors)
            .Cascade(CascadeMode.Stop)
            .Must(vendors => vendors is not null && vendors.All(v => v is not null))
            .WithMessage("The vendors must be a list of vendors.")
            .Must(vendors => FindRepeated(vendors) is null)
            .WithMessage(p => $"{FindRepeated(p.Vendors)} is listed twice. Give each entry a different SKU, or remove one.");
        RuleForEach(p => p.Vendors).SetValidator(new PartVendorInputValidator());
    }

    /// <summary>Names the first vendor that is entered more than once with the same SKU.</summary>
    private static string? FindRepeated(IReadOnlyList<PartVendorInput> vendors) => vendors
        .Where(v => !string.IsNullOrWhiteSpace(v.VendorName))
        .GroupBy(v => (Vendor.Normalize(v.VendorName!), (v.Sku ?? "").Trim()))
        .FirstOrDefault(g => g.Count() > 1)?
        .First().VendorName!.Trim();
}

public class PartVendorInputValidator : AbstractValidator<PartVendorInput>
{
    public PartVendorInputValidator()
    {
        RuleFor(v => v.VendorName)
            .NotEmpty().WithMessage("Enter the vendor's name.")
            .MaximumLength(PartLimits.ShortText).WithMessage("The vendor's name can have at most {MaxLength} characters.");
        RuleFor(v => v.Sku)
            .MaximumLength(PartLimits.ShortText).WithMessage("The SKU can have at most {MaxLength} characters.");
        RuleFor(v => v.Url)
            .MaximumLength(PartLimits.Url).WithMessage("The link can have at most {MaxLength} characters.")
            .Must(BeAWebAddress).WithMessage("The link must start with http:// or https://.");
        RuleFor(v => v.UnitPrice)
            .InclusiveBetween(0, 999_999_999).WithMessage("The unit price must be between 0 and 999,999,999.");
        RuleFor(v => v.Currency)
            .NotEmpty().When(v => v.UnitPrice is not null, ApplyConditionTo.CurrentValidator)
            .WithMessage("Enter a currency for the price.")
            .Matches("^[A-Za-z]{3}$").Unless(v => string.IsNullOrEmpty(v.Currency), ApplyConditionTo.CurrentValidator)
            .WithMessage("The currency must be a three-letter code, such as EUR.");
    }

    /// <summary>The link is shown as a clickable address, so only web addresses are safe to store.</summary>
    private static bool BeAWebAddress(string? url) =>
        string.IsNullOrWhiteSpace(url)
        || (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));
}
