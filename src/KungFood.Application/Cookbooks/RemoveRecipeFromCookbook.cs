using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Takes a recipe out of a cookbook. A recipe that is not in it is left as it is.</summary>
public sealed record RemoveRecipeFromCookbook(Caller Caller, Guid CookbookId, Guid RecipeId)
    : IHouseholdScoped;
