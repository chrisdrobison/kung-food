namespace KungFood.Domain.Recipes;

/// <summary>Who saved a version of a recipe, and what kind of save it was.</summary>
/// <param name="AccountId">The account that saved it, which may belong to another household.</param>
/// <param name="OtherHouseholdId">The household of that account when it is not the household that has the recipe; null otherwise.</param>
/// <param name="TagsOnly">Whether the save only changed tags across the household's recipes: a rename, or suggested tags accepted.</param>
public sealed record RecipeSavedBy(
    Guid AccountId,
    Guid? OtherHouseholdId = null,
    bool TagsOnly = false
)
{
    public static implicit operator RecipeSavedBy(Guid accountId) => new(accountId);
}
