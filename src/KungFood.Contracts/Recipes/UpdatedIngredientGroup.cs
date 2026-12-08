namespace KungFood.Contracts;

/// <param name="Id">The id of an ingredient group of this recipe, to keep it. Omitted for a new group.</param>
/// <param name="Name">A section name such as Marinade, up to 100 characters. Omitted for an unnamed group.</param>
/// <param name="Lines">The ingredient lines in order. Omitted means none.</param>
public sealed record UpdatedIngredientGroup(
    Guid? Id,
    string? Name,
    IReadOnlyList<UpdatedIngredientLine>? Lines
);
