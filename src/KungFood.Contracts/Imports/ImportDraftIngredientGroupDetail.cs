namespace KungFood.Contracts;

/// <param name="Name">The group's heading, or null for an unnamed group. Structured data has no groups, so today there is one unnamed group.</param>
/// <param name="Lines">The lines in the page's order.</param>
public sealed record ImportDraftIngredientGroupDetail(
    string? Name,
    IReadOnlyList<ImportDraftLineDetail> Lines
);
