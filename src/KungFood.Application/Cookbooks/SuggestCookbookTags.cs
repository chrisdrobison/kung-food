using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>
/// Asks a model to suggest tags for the recipes of a cookbook of the caller's household. Nothing is saved.
/// The answer is empty, and no model is asked, when the cookbook has no recipe.
/// </summary>
public sealed record SuggestCookbookTags(Caller Caller, Guid CookbookId) : IHouseholdScoped;
