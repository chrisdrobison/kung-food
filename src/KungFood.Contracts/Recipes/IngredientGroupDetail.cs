namespace KungFood.Contracts;

/// <param name="Id">The group's id.</param>
/// <param name="Name">The section name, or null for an unnamed group.</param>
/// <param name="Lines">The ingredient lines in order.</param>
public sealed record IngredientGroupDetail(
    Guid Id,
    string? Name,
    IReadOnlyList<IngredientLineDetail> Lines
);
