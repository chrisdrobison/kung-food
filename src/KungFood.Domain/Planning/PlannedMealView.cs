namespace KungFood.Domain.Planning;

/// <summary>
/// A planned meal as it is read. <paramref name="Title"/> is the recipe's current title, or the one kept when planned once <paramref name="RecipeGone"/>;
/// null for eating out. <paramref name="EaterIds"/> are the planned eaters who are still in the household; <paramref name="Everyone"/> says they are all of it.
/// </summary>
public sealed record PlannedMealView(
    PlannedMeal Meal,
    string? Title,
    bool RecipeGone,
    IReadOnlyList<Guid> EaterIds,
    bool Everyone
);
