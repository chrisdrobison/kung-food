using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Records an import for the caller's household: of a web page at <paramref name="Url"/>, which is queued for fetching, or of the recipe text in <paramref name="Text"/>, which is kept and drafted at once. Exactly one is given.</summary>
public sealed record StartImport(Caller Caller, string? Url, string? Text = null)
    : IHouseholdScoped;
