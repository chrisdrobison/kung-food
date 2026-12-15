namespace KungFood.Application.Planning;

/// <summary>
/// A recipe to put on a day. <paramref name="Scale"/> is an exact fraction or decimal as typed ("3/2", "0.5"), scale 1 when null;
/// <paramref name="EaterIds"/> null means everyone in the household; <paramref name="Note"/> is optional. With <paramref name="Leftovers"/>
/// the pick is leftovers, not a recipe meal: <paramref name="RecipeId"/> is the recipe of the meal they are of, which the week must hold on that
/// day or an earlier one, or which another pick of the same change adds.
/// </summary>
public sealed record ProposalPick(
    DateOnly Day,
    Guid RecipeId,
    string? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    string? Note = null,
    bool Leftovers = false
);
