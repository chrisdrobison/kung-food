namespace KungFood.Domain.CookLog;

/// <summary>An eater's newest verdict on a recipe, and the date it was cooked on.</summary>
public sealed record RecipeEaterVerdict(
    Guid RecipeId,
    Guid EaterId,
    Verdict Verdict,
    DateOnly CookedOn
);
