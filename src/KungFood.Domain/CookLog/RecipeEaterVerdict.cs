namespace KungFood.Domain.CookLog;

/// <summary>One of an eater's newest verdicts on a recipe, and the date it was cooked on.</summary>
public sealed record RecipeEaterVerdict(
    Guid RecipeId,
    Guid EaterId,
    Verdict Verdict,
    DateOnly CookedOn
);
