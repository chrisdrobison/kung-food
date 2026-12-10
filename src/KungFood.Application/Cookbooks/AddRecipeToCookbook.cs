using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Puts a recipe at the end of a cookbook. A recipe already in it stays where it is.</summary>
public sealed record AddRecipeToCookbook(Caller Caller, Guid CookbookId, Guid RecipeId)
    : IHouseholdScoped;
