using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Makes <paramref name="Tags"/> the tags of a recipe of the caller's household, in that order, as its next version, and changes nothing else in it.
/// None removes them all, and the tags it has already make no version.
/// </summary>
public sealed record SetRecipeTags(Caller Caller, Guid RecipeId, IReadOnlyList<string> Tags)
    : IHouseholdScoped;
