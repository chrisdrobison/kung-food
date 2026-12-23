namespace KungFood.Contracts;

/// <summary>An eater's newest verdict on a recipe, on a list.</summary>
/// <param name="EaterId">The eater's id.</param>
/// <param name="EaterName">The name the eater has now.</param>
/// <param name="Verdict">What the eater thought.</param>
/// <param name="CookedOn">The date of the cook that holds this verdict.</param>
public sealed record RecipeListVerdictDetail(
    Guid EaterId,
    string EaterName,
    CookLogVerdictKind Verdict,
    DateOnly CookedOn
);
