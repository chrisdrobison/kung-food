using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>
/// Remembers for the household that every two of the recipes are different, so they are not found as duplicates again, or forgets it.
/// </summary>
public sealed record SetRecipesDifferent(
    Caller Caller,
    Guid CookbookId,
    IReadOnlyList<Guid> RecipeIds,
    bool Different
) : IHouseholdScoped;
