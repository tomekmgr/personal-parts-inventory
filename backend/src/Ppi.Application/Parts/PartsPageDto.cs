namespace Ppi.Application.Parts;

/// <param name="Page">The page that the items are from, which can be lower than the one asked for.</param>
/// <param name="Total">How many parts there are on all pages together.</param>
public sealed record PartsPageDto(List<PartDto> Items, int Page, int Total);
