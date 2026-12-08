namespace KungFood.Contracts;

/// <summary>A recipe with its groups, lines and steps in the order they were given.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="IngredientGroups">The ingredient groups in order.</param>
/// <param name="StepGroups">The step groups in order.</param>
public sealed record RecipeDetail(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    IReadOnlyList<IngredientGroupDetail> IngredientGroups,
    IReadOnlyList<StepGroupDetail> StepGroups
);
