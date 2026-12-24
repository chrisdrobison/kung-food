using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Chooses the recipe whose picture a cookbook of the caller's household shows; null goes back to the automatic one.</summary>
public sealed record SetCookbookCover(Caller Caller, Guid CookbookId, Guid? RecipeId)
    : IHouseholdScoped;
