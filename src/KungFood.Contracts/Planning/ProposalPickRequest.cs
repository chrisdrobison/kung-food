namespace KungFood.Contracts;

/// <summary>A recipe to put on a day, or leftovers of one.</summary>
/// <param name="Day">The calendar date, <c>yyyy-MM-dd</c>, a day of the week.</param>
/// <param name="RecipeId">The recipe's id. For leftovers, the recipe of the meal they are of.</param>
/// <param name="EaterIds">Who eats it; leave out for everyone in the household. Not empty, each once, each in the household.</param>
/// <param name="Leftovers">True to add leftovers of the recipe's meal, which the week must hold on that day or an earlier one or this request must add; not a second meal of the recipe. Leave out for a recipe meal.</param>
/// <param name="Scale">A whole number to cook a recipe meal at, 2 for a meal that leftovers are of; leave out for 1. Not read for leftovers.</param>
public sealed record ProposalPickRequest(
    DateOnly Day,
    Guid RecipeId,
    IReadOnlyList<Guid>? EaterIds = null,
    bool Leftovers = false,
    int? Scale = null
);
