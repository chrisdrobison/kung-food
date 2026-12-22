namespace KungFood.Contracts;

/// <summary>An eater who does not eat a food that some lines of a recipe are about.</summary>
/// <param name="EaterId">The eater's id.</param>
/// <param name="EaterName">What the household calls them.</param>
/// <param name="Food">The catalogue food's id.</param>
/// <param name="FoodName">The food's name in the catalogue.</param>
/// <param name="Kind">Why they do not eat it.</param>
/// <param name="LineIds">The recipe's ingredient lines the catalogue matched to the food, or that link to a recipe with the food in it, in recipe order.</param>
public sealed record RecipeFoodConflictDetail(
    Guid EaterId,
    string EaterName,
    string Food,
    string FoodName,
    FoodExclusionKind Kind,
    IReadOnlyList<Guid> LineIds
);
