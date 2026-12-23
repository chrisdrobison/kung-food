namespace KungFood.Domain.Eaters;

/// <summary>An eater who does not eat a food that some lines of a recipe are about, or bring through a linked recipe. <paramref name="LineIds"/> are those lines, in recipe order.</summary>
public sealed record RecipeFoodConflict(
    Guid EaterId,
    string EaterName,
    string FoodId,
    string FoodName,
    FoodExclusionKind Kind,
    IReadOnlyList<Guid> LineIds
);
