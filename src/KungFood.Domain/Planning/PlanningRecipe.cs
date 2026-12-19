namespace KungFood.Domain.Planning;

/// <summary>A cooked recipe: when it was last cooked, each eater's newest verdict and who refused it at their last two verdicts.</summary>
public sealed record PlanningRecipe(
    Guid Id,
    string Title,
    DateOnly LastCookedOn,
    IReadOnlyList<PlanningVerdict> Verdicts,
    IReadOnlyList<Guid> RefusedTwiceBy
);
