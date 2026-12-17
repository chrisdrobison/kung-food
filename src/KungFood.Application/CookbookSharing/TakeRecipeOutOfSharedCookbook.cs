using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>An editing household takes a recipe out of a cookbook shared with it. The recipe stays in the household that has it. One that is not in the cookbook is left as it is.</summary>
public sealed record TakeRecipeOutOfSharedCookbook(Caller Caller, Guid CookbookId, Guid RecipeId)
    : IHouseholdScoped;
