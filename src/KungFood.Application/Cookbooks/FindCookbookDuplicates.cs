using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>
/// Finds the recipes of a cookbook of the caller's household that look like the same dish, in groups. Nothing is saved and no model is asked.
/// The answer is empty, and no recipe is read, when the cookbook has fewer than 2 recipes.
/// </summary>
public sealed record FindCookbookDuplicates(Caller Caller, Guid CookbookId) : IHouseholdScoped;
