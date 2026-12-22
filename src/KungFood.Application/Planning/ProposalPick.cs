namespace KungFood.Application.Planning;

/// <summary>A recipe, or leftovers of one, to put on a day.</summary>
/// <param name="RecipeId">The recipe, or the recipe of the meal the leftovers are of.</param>
/// <param name="Scale">An exact fraction or decimal as typed ("3/2", "0.5"); null means 1.</param>
/// <param name="EaterIds">Who eats; null means everyone in the household.</param>
/// <param name="Leftovers">Whether the pick is leftovers of a meal on that day or an earlier one.</param>
public sealed record ProposalPick(
    DateOnly Day,
    Guid RecipeId,
    string? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    string? Note = null,
    bool Leftovers = false
);
